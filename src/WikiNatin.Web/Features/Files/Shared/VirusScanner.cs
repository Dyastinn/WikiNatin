using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using Microsoft.Extensions.Options;

namespace WikiNatin.Web.Features.Files;

public enum ScanResult
{
    Clean,
    Infected,

    // The scanner is off, too slow, or refused the file. Nobody knows if it is safe.
    Failed,
}

// Asks ClamAV about an upload, when who installs the app turned that on (docs/install.md).
public class VirusScanner(IOptions<FileSettings> settings, ILogger<VirusScanner> logger)
{
    private const int ChunkSize = 64 * 1024;
    private const int MaxAnswerLength = 1000;
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    // Without a scanner, everything is clean. Afterwards, the content is at its start again.
    public async Task<ScanResult> ScanAsync(Stream content, CancellationToken cancellationToken)
    {
        var address = settings.Value.ScannerAddress;
        if (string.IsNullOrEmpty(address))
        {
            return ScanResult.Clean;
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Limit);
        try
        {
            var answer = await AskAsync(address, content, limit.Token);
            if (answer.EndsWith(" FOUND", StringComparison.Ordinal))
            {
                logger.LogWarning("The virus scanner refused an upload: {Answer}", answer);
                return ScanResult.Infected;
            }

            if (answer == "stream: OK")
            {
                return ScanResult.Clean;
            }

            logger.LogError("The virus scanner could not check an upload: {Answer}", answer);
            return ScanResult.Failed;
        }
        catch (Exception error) when (error is SocketException or IOException
            || (error is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogError(error, "The virus scanner does not answer.");
            return ScanResult.Failed;
        }
        finally
        {
            content.Position = 0;
        }
    }

    // The INSTREAM command of clamd: pieces with their length in front, and a length of 0 at the end.
    private static async Task<string> AskAsync(string address, Stream content, CancellationToken cancellationToken)
    {
        var colon = address.LastIndexOf(':');
        using var client = new TcpClient();
        await client.ConnectAsync(address[..colon], int.Parse(address[(colon + 1)..]), cancellationToken);
        await using var connection = client.GetStream();
        await connection.WriteAsync("zINSTREAM\0"u8.ToArray(), cancellationToken);

        var chunk = new byte[4 + ChunkSize];
        int length;
        do
        {
            length = await content.ReadAsync(chunk.AsMemory(4), cancellationToken);
            BinaryPrimitives.WriteInt32BigEndian(chunk, length);
            await connection.WriteAsync(chunk.AsMemory(0, 4 + length), cancellationToken);
        }
        while (length > 0);

        var answer = new byte[MaxAnswerLength];
        var read = await connection.ReadAtLeastAsync(answer, answer.Length, throwOnEndOfStream: false, cancellationToken);
        return Encoding.UTF8.GetString(answer, 0, read).TrimEnd('\0', '\n');
    }
}
