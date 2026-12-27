using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace WikiNatin.IntegrationTests;

// Plays the sign-in service of a company, such as Microsoft or Google, with real signatures. The app asks it instead of
// the internet. A test plays the person: ask the app to sign in, give that address to SignIn, and open what comes back.
public sealed class FakeCompany : HttpMessageHandler
{
    public const string Authority = "https://login.example.com/our-company";
    public const string ClientId = "wiki";
    public const string ClientSecret = "secret of the wiki";

    private readonly RsaSecurityKey key = new(RSA.Create(2048)) { KeyId = "1" };
    private readonly Dictionary<string, (string Challenge, string Nonce)> codes = [];

    // Who is signed in at the company.
    public Dictionary<string, object> Person { get; } = [];

    // Something else signs the answer, such as an attacker.
    public bool HasWrongKey { get; set; }

    public string Audience { get; set; } = ClientId;

    public bool IsDown { get; set; }

    // The address of the app that the company sends the browser to.
    public string SignIn(Uri asked)
    {
        var query = QueryHelpers.ParseQuery(asked.Query);
        var code = Guid.NewGuid().ToString("N");
        codes[code] = (query["code_challenge"]!, query["nonce"]!);
        return QueryHelpers.AddQueryString(query["redirect_uri"]!, new Dictionary<string, string?> { ["code"] = code, ["state"] = query["state"] });
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (IsDown)
        {
            throw new HttpRequestException("The company is down.");
        }

        return request.RequestUri!.AbsolutePath switch
        {
            "/our-company/.well-known/openid-configuration" => Answer(new Dictionary<string, object>
            {
                ["issuer"] = Authority,
                ["authorization_endpoint"] = $"{Authority}/authorize",
                ["token_endpoint"] = $"{Authority}/token",
                ["userinfo_endpoint"] = $"{Authority}/userinfo",
                ["jwks_uri"] = $"{Authority}/keys",
            }),
            "/our-company/keys" => Answer(new { keys = new[] { GetPublicKey() } }),
            "/our-company/token" => ChangeCode(QueryHelpers.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken))),
            "/our-company/userinfo" => Answer(Person),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    // Only for the app itself, only once, and only with the secret it made for this code (PKCE).
    private HttpResponseMessage ChangeCode(Dictionary<string, Microsoft.Extensions.Primitives.StringValues> form)
    {
        if (form["client_id"] != ClientId || form["client_secret"] != ClientSecret || !codes.Remove(form["code"]!, out var asked)
            || Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(form["code_verifier"]!))) != asked.Challenge)
        {
            return new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = JsonContent.Create(new { error = "invalid_grant" }) };
        }

        var signer = HasWrongKey ? new RsaSecurityKey(RSA.Create(2048)) { KeyId = "1" } : key;
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Authority,
            Audience = Audience,
            Claims = new Dictionary<string, object>(Person) { ["nonce"] = asked.Nonce },
            Expires = DateTime.UtcNow.AddMinutes(5),
            SigningCredentials = new SigningCredentials(signer, SecurityAlgorithms.RsaSha256),
        });
        return Answer(new { access_token = "x", token_type = "Bearer", expires_in = 300, id_token = token });
    }

    private object GetPublicKey()
    {
        var numbers = key.Rsa.ExportParameters(includePrivateParameters: false);
        return new
        {
            kty = "RSA",
            use = "sig",
            kid = "1",
            n = Base64Url.EncodeToString(numbers.Modulus),
            e = Base64Url.EncodeToString(numbers.Exponent),
        };
    }

    private static HttpResponseMessage Answer(object value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };
}
