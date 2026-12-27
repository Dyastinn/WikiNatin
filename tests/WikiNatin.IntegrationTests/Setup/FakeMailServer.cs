using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MimeKit;

namespace WikiNatin.IntegrationTests;

// Speaks enough SMTP to take emails, without encryption. With an error, it refuses everyone it should send to.
public sealed class FakeMailServer : IAsyncDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly string? error;
    private readonly Task work;

    public FakeMailServer(string? error = null)
    {
        this.error = error;
        listener.Start();
        work = AnswerAsync();
    }

    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    public ConcurrentQueue<MimeMessage> Received { get; } = new();

    // The app sends in the background.
    public async Task<MimeMessage> WaitForAsync(int count)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (Received.Count < count)
        {
            await Task.Delay(20, limit.Token);
        }

        return Received.ElementAt(count - 1);
    }

    public async ValueTask DisposeAsync()
    {
        listener.Stop();
        await work;
    }

    private async Task AnswerAsync()
    {
        try
        {
            while (true)
            {
                using var client = await listener.AcceptTcpClientAsync();
                try
                {
                    await TalkAsync(client.GetStream());
                }
                catch (IOException)
                {
                    // The app hung up.
                }
            }
        }
        catch (Exception stopped) when (stopped is SocketException or ObjectDisposedException or InvalidOperationException)
        {
            // The test is done. It is InvalidOperationException when it stops between two emails.
        }
    }

    private async Task TalkAsync(NetworkStream stream)
    {
        using var reader = new StreamReader(stream, Encoding.Latin1);
        await using var writer = new StreamWriter(stream, Encoding.Latin1) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 test");
        while (await reader.ReadLineAsync() is { } line)
        {
            switch (line.Split(' ', ':')[0].ToUpperInvariant())
            {
                case "RCPT" when error is not null:
                    await writer.WriteLineAsync($"{error} {line}");
                    break;

                case "DATA":
                    await writer.WriteLineAsync("354 go on");
                    var text = new StringBuilder();
                    while (await reader.ReadLineAsync() is { } part && part != ".")
                    {
                        text.Append(part.StartsWith('.') ? part[1..] : part).Append("\r\n");
                    }

                    Received.Enqueue(await MimeMessage.LoadAsync(new MemoryStream(Encoding.Latin1.GetBytes(text.ToString()))));
                    await writer.WriteLineAsync("250 ok");
                    break;

                case "QUIT":
                    await writer.WriteLineAsync("221 bye");
                    return;

                default:
                    await writer.WriteLineAsync("250 ok");
                    break;
            }
        }
    }
}
