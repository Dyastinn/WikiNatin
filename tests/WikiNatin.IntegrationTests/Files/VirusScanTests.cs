using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using WikiNatin.Data;

namespace WikiNatin.IntegrationTests.Files;

// With a stand-in that speaks like ClamAV. The real one is in tests/install-test.sh.
public class VirusScanTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Clean_file_is_added_after_the_scanner_saw_all_of_it()
    {
        await using var scanner = new Scanner("stream: OK");
        await using var app = await postgres.StartAppAsync(scanner: scanner.Address);
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");
        var content = Encoding.ASCII.GetBytes(new string('a', 150_000));

        var added = await app.CreateClient().UploadAsync($"/pages/attach/{page}", "plan.txt", content);

        Assert.Contains("plan.txt", await added.Content.ReadAsStringAsync());
        Assert.Equal(content, Assert.Single(scanner.Seen));
        var file = await ReadAsync(app, db => db.Files.SingleAsync());
        Assert.Equal(content, await app.CreateClient().GetByteArrayAsync($"/files/{file.Id}"));
    }

    [Theory]
    [InlineData("stream: Eicar-Test-Signature FOUND", "found something harmful")]
    [InlineData("INSTREAM size limit exceeded. ERROR", "be checked for viruses right now")]
    [InlineData("", "be checked for viruses right now")]
    public async Task Other_answers_refuse_the_file(string answer, string error)
    {
        await using var scanner = new Scanner(answer);
        await using var app = await postgres.StartAppAsync(scanner: scanner.Address);
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");

        var refused = await app.CreateClient().UploadAsync($"/pages/attach/{page}", "plan.txt", "The plan"u8.ToArray());

        Assert.Contains(error, await refused.Content.ReadAsStringAsync());
        Assert.Equal(0, await ReadAsync(app, db => db.Files.CountAsync()));
        Assert.False(Directory.Exists(app.FilesFolder));
    }

    [Fact]
    public async Task Without_an_answer_nothing_is_added_also_no_image()
    {
        var scanner = new Scanner("");
        await scanner.DisposeAsync();
        await using var app = await postgres.StartAppAsync(scanner: scanner.Address);
        var page = await app.CreatePageAsync(await app.CreateSpaceAsync("Network"), "Reset");

        var refused = await app.CreateClient().UploadAsync(
            $"/files/images?item={page}", "map.png", TestFiles.CreateImage(SKEncodedImageFormat.Png));

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("be checked for viruses right now", await refused.Content.ReadAsStringAsync());
        Assert.Equal(0, await ReadAsync(app, db => db.Files.CountAsync()));
    }

    private static async Task<T> ReadAsync<T>(TestApp app, Func<WikiDbContext, Task<T>> read)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await read(scope.ServiceProvider.GetRequiredService<WikiDbContext>());
    }

    // Reads what clamd would, and always gives the same answer.
    private sealed class Scanner : IAsyncDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        private readonly Task work;

        public Scanner(string answer)
        {
            listener.Start();
            Address = listener.LocalEndpoint.ToString()!;
            work = AnswerAsync(answer);
        }

        public string Address { get; }

        public List<byte[]> Seen { get; } = [];

        public async ValueTask DisposeAsync()
        {
            listener.Stop();
            await work;
        }

        private async Task AnswerAsync(string answer)
        {
            try
            {
                while (true)
                {
                    using var client = await listener.AcceptTcpClientAsync();
                    await using var stream = client.GetStream();
                    var command = new byte[10];
                    await stream.ReadExactlyAsync(command);
                    Assert.Equal("zINSTREAM\0"u8.ToArray(), command);
                    using var content = new MemoryStream();
                    var length = new byte[4];
                    while (true)
                    {
                        await stream.ReadExactlyAsync(length);
                        var chunk = new byte[BinaryPrimitives.ReadInt32BigEndian(length)];
                        if (chunk.Length == 0)
                        {
                            break;
                        }

                        await stream.ReadExactlyAsync(chunk);
                        content.Write(chunk);
                    }

                    Seen.Add(content.ToArray());
                    await stream.WriteAsync(Encoding.ASCII.GetBytes($"{answer}\0"));
                }
            }
            catch (Exception error) when (error is SocketException or ObjectDisposedException or OperationCanceledException)
            {
                // The test is done.
            }
        }
    }
}
