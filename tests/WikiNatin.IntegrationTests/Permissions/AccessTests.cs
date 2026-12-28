using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WikiNatin.Data;
using WikiNatin.Web.Features.Permissions;

namespace WikiNatin.IntegrationTests.Permissions;

// Who can do what on a fixed tree:
//
//   Network
//     Welcome             page
//     Wi-Fi               section
//       Zones             page
//       Office            section
//         Reset           page
//     Servers             section
//       Passwords         private section
//         Router          page
//         Keys            private page
//   Other
//     Elsewhere           page
public class AccessTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>, IAsyncLifetime
{
    private readonly Dictionary<string, long> items = [];
    private TestApp app = null!;
    private AsyncServiceScope scope;
    private WikiDbContext db = null!;

    public async Task InitializeAsync()
    {
        app = await postgres.StartAppAsync();
        scope = app.Services.CreateAsyncScope();
        db = scope.ServiceProvider.GetRequiredService<WikiDbContext>();

        var network = items["Network"] = await app.CreateSpaceAsync("Network");
        items["Welcome"] = await app.CreatePageAsync(network, "Welcome");
        items["Wi-Fi"] = await app.CreateSectionAsync(network, "Wi-Fi");
        items["Zones"] = await app.CreatePageAsync(network, "Zones", items["Wi-Fi"]);
        items["Office"] = await app.CreateSectionAsync(network, "Office", items["Wi-Fi"]);
        items["Reset"] = await app.CreatePageAsync(network, "Reset", items["Office"]);
        items["Servers"] = await app.CreateSectionAsync(network, "Servers");
        items["Passwords"] = await app.CreateSectionAsync(network, "Passwords", items["Servers"]);
        items["Router"] = await app.CreatePageAsync(network, "Router", items["Passwords"]);
        items["Keys"] = await app.CreatePageAsync(network, "Keys", items["Passwords"]);
        items["Other"] = await app.CreateSpaceAsync("Other");
        items["Elsewhere"] = await app.CreatePageAsync(items["Other"], "Elsewhere");
        await SetPrivateAsync("Passwords", true);
        await SetPrivateAsync("Keys", true);
    }

    public async Task DisposeAsync()
    {
        await scope.DisposeAsync();
        await app.DisposeAsync();
    }

    [Fact]
    public async Task Everyone_can_do_exactly_what_they_were_given()
    {
        // V = view, E = edit, M = manage, - = nothing. Each user has one role for each grant.
        (string Grants, string Expected)[] table =
        [
            //                              Network Welcome Wi-Fi Zones Office Reset Servers Passwords Router Keys Other Elsewhere
            ("Admin",                      "M       M       M     M     M      M     M       M         M      M    M     M"),
            ("",                           "-       -       -     -     -      -     -       -         -      -    -     -"),

            // On the space: everything in it, except what is private.
            ("Network V",                  "V       V       V     V     V      V     V       -         -      -    -     -"),
            ("Network E",                  "E       E       E     E     E      E     E       -         -      -    -     -"),
            ("Network M",                  "M       M       M     M     M      M     M       -         -      -    -     -"),

            // On a section: what is in it, but not what is next to it or above it.
            ("Wi-Fi V",                    "-       -       V     V     V      V     -       -         -      -    -     -"),
            ("Office M",                   "-       -       -     -     M      M     -       -         -      -    -     -"),
            ("Servers M",                  "-       -       -     -     -      -     M       -         -      -    -     -"),

            // On a page.
            ("Reset E",                    "-       -       -     -     -      E     -       -         -      -    -     -"),

            // Private: only what is given there or deeper.
            ("Passwords E",                "-       -       -     -     -      -     -       E         E      -    -     -"),
            ("Router V",                   "-       -       -     -     -      -     -       -         V      -    -     -"),
            ("Keys M",                     "-       -       -     -     -      -     -       -         -      M    -     -"),

            // Several roles: the highest level counts, but never through something private.
            ("Network V, Wi-Fi E",         "V       V       E     E     E      E     V       -         -      -    -     -"),
            ("Network M, Office V",        "M       M       M     M     M      M     M       -         -      -    -     -"),
            ("Network M, Passwords V",     "M       M       M     M     M      M     M       V         V      -    -     -"),
            ("Passwords V, Keys E",        "-       -       -     -     -      -     -       V         V      E    -     -"),
            ("Other V, Zones E",           "-       -       -     E     -      -     -       -         -      -    V     V"),

            // In all spaces: like on each space, so still not what is private.
            ("Everywhere V",               "V       V       V     V     V      V     V       -         -      -    V     V"),
            ("Everywhere M",               "M       M       M     M     M      M     M       -         -      -    M     M"),
            ("Everywhere V, Network E",    "E       E       E     E     E      E     E       -         -      -    V     V"),
            ("Everywhere E, Network V",    "E       E       E     E     E      E     E       -         -      -    E     E"),
            ("Everywhere V, Passwords M",  "V       V       V     V     V      V     V       M         M      -    V     V"),
            ("Everywhere E, Everywhere V", "E       E       E     E     E      E     E       -         -      -    E     E"),
        ];

        foreach (var (grants, expected) in table)
        {
            var user = await CreateUserAsync(grants);
            var actual = string.Join(" ", (await GetLevelsAsync(user)).Select(Show));

            Assert.Equal((grants, string.Join(' ', expected.Split(' ', StringSplitOptions.RemoveEmptyEntries))), (grants, actual));
            await AssertListAgreesAsync(user);
            await AssertWhoHasAccessAgreesAsync(user);
        }
    }

    [Fact]
    public async Task Changes_count_right_away()
    {
        var user = await CreateUserAsync("Network V");

        await SetPrivateAsync("Passwords", false);
        Assert.Equal(AccessLevel.View, await GetLevelAsync(user, "Router"));
        Assert.Equal(AccessLevel.None, await GetLevelAsync(user, "Keys"));

        await SetPrivateAsync("Wi-Fi", true);
        Assert.Equal(AccessLevel.None, await GetLevelAsync(user, "Reset"));

        await db.Grants.ExecuteUpdateAsync(set => set.SetProperty(grant => grant.Level, AccessLevel.Manage));
        Assert.Equal(AccessLevel.Manage, await GetLevelAsync(user, "Welcome"));

        await db.Grants.ExecuteDeleteAsync();
        Assert.Equal(AccessLevel.None, await GetLevelAsync(user, "Welcome"));
    }

    [Fact]
    public async Task Deleting_a_role_takes_its_access_away()
    {
        var user = await CreateUserAsync("Network M");

        await db.Roles.Where(role => role.Name != Role.Admin).ExecuteDeleteAsync();

        Assert.Equal(AccessLevel.None, await GetLevelAsync(user, "Welcome"));
        Assert.Empty(await db.Grants.ToListAsync());
    }

    [Fact]
    public async Task Deleted_or_missing_content_gives_no_access_not_even_to_admin()
    {
        var admin = await CreateUserAsync("Admin");
        await db.Nodes.Where(node => node.Id == items["Welcome"])
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.DeletedAt, DateTimeOffset.UtcNow));
        await db.Spaces.Where(space => space.Id == items["Other"])
            .ExecuteUpdateAsync(set => set.SetProperty(space => space.DeletedAt, DateTimeOffset.UtcNow));
        items["Missing"] = 999;

        foreach (var name in new[] { "Welcome", "Other", "Elsewhere", "Missing" })
        {
            Assert.Equal((name, AccessLevel.None), (name, await GetLevelAsync(admin, name)));
        }

        var listed = await db.AccessInSpaces(admin, null).Select(access => access.NodeId).ToListAsync();
        Assert.DoesNotContain(items["Welcome"], listed);
        Assert.DoesNotContain(items["Elsewhere"], listed);
        Assert.Contains(items["Reset"], listed);
    }

    [Theory]
    [InlineData(true, true, 1)]
    [InlineData(false, false, 1)]
    [InlineData(true, false, 0)]
    [InlineData(true, false, 4)]
    public async Task Database_refuses_a_grant_that_makes_no_sense(bool hasSpace, bool hasNode, int level)
    {
        db.Grants.Add(new Grant
        {
            RoleId = await db.Roles.Select(role => role.Id).SingleAsync(),
            SpaceId = hasSpace ? items["Network"] : null,
            NodeId = hasNode ? items["Wi-Fi"] : null,
            Level = (AccessLevel)level,
        });

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.CheckViolation, ((PostgresException)error.InnerException!).SqlState);
    }

    [Theory]
    [InlineData("Network")]
    [InlineData("Wi-Fi")]
    public async Task Role_has_one_level_in_a_place(string place)
    {
        var role = await db.Roles.Select(role => role.Id).SingleAsync();
        db.Grants.Add(CreateGrant(role, place, AccessLevel.View));
        db.Grants.Add(CreateGrant(role, place, AccessLevel.Edit));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    private static string Show(AccessLevel level) => level == AccessLevel.None ? "-" : level.ToString()[..1];

    private bool IsSpace(string name) => name is "Network" or "Other";

    private Grant CreateGrant(long role, string place, AccessLevel level) => new()
    {
        RoleId = role,
        SpaceId = IsSpace(place) ? items[place] : null,
        NodeId = IsSpace(place) ? null : items[place],
        Level = level,
    };

    // Such as "Network V, Wi-Fi E".
    private async Task<long> CreateUserAsync(string grants)
    {
        var name = $"{Guid.NewGuid():N}";
        await app.CreateUserAsync(name, isAdmin: grants == "Admin");
        var user = await db.Users.Where(user => user.Name == name).Select(user => user.Id).SingleAsync();
        if (grants is "Admin" or "")
        {
            return user;
        }

        foreach (var grant in grants.Split(", "))
        {
            var level = Enum.GetValues<AccessLevel>().Single(level => Show(level) == grant[^1..]);
            var role = new Role { Name = $"{Guid.NewGuid():N}" };
            db.Roles.Add(role);
            await db.SaveChangesAsync();
            db.UserRoles.Add(new IdentityUserRole<long> { UserId = user, RoleId = role.Id });
            if (grant[..^2] == "Everywhere")
            {
                role.AllSpacesLevel = level;
            }
            else
            {
                db.Grants.Add(CreateGrant(role.Id, grant[..^2], level));
            }

            await db.SaveChangesAsync();
        }

        return user;
    }

    private Task<AccessLevel> GetLevelAsync(long user, string name)
    {
        var id = items[name];
        return IsSpace(name)
            ? db.Users.Take(1).Select(_ => db.AccessToSpace(user, id)).SingleAsync()
            : db.Users.Take(1).Select(_ => db.AccessToNode(user, id)).SingleAsync();
    }

    private async Task<List<AccessLevel>> GetLevelsAsync(long user)
    {
        var levels = new List<AccessLevel>();
        foreach (var name in items.Keys)
        {
            levels.Add(await GetLevelAsync(user, name));
        }

        return levels;
    }

    // The list and the check of one item are separate SQL, so they have to give the same answer.
    private async Task AssertListAgreesAsync(long user)
    {
        var expected = new Dictionary<long, AccessLevel>();
        foreach (var name in items.Keys.Where(name => !IsSpace(name)))
        {
            if (await GetLevelAsync(user, name) is var level and not AccessLevel.None)
            {
                expected[items[name]] = level;
            }
        }

        var everywhere = await db.AccessInSpaces(user, null).ToDictionaryAsync(access => access.NodeId, access => access.Level);
        Assert.Equal(expected.OrderBy(pair => pair.Key), everywhere.OrderBy(pair => pair.Key));

        var elsewhere = await db.AccessInSpaces(user, items["Other"]).Select(access => access.NodeId).ToListAsync();
        Assert.Equal(expected.Keys.Where(id => id == items["Elsewhere"]), elsewhere);
    }

    // "Who has access" is separate SQL too. The highest level of the user's roles in it is what the user can do.
    private async Task AssertWhoHasAccessAgreesAsync(long user)
    {
        var roles = await db.UserRoles.Where(member => member.UserId == user).Select(member => member.RoleId).ToListAsync();
        foreach (var name in items.Keys)
        {
            var place = IsSpace(name) ? AccessPlace.ForSpace(items[name]) : AccessPlace.ForNode(items[name]);
            var listed = await scope.ServiceProvider.GetRequiredService<ListAccessHandler>()
                .HandleAsync(new ListAccessQuery(app.AdminId, place), CancellationToken.None);
            var level = listed.Where(role => roles.Contains(role.RoleId)).Select(role => role.Level).DefaultIfEmpty().Max();

            Assert.Equal((name, await GetLevelAsync(user, name)), (name, level));
        }
    }

    private Task SetPrivateAsync(string name, bool isPrivate)
    {
        var id = items[name];
        return db.Nodes.Where(node => node.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(node => node.IsPrivate, isPrivate));
    }
}
