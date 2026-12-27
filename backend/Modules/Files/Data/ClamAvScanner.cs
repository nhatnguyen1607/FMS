using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using Fms.Files.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Fms.Files.Data;

/// <summary>
/// Sends the content to the ClamAV service (clamd) in <c>VirusScan:Host</c> with its INSTREAM command: parts with their length in front,
/// then a length of zero. Every answer that does not clearly say the file is clean counts as not clean.
/// </summary>
internal sealed class ClamAvScanner(IConfiguration configuration, IHostEnvironment environment, ILogger<ClamAvScanner> logger) : IVirusScanner
{
    private const int UsualPort = 3310;
    private const int PartLength = 128 * 1024;
    private const int LongestReply = 4096;
    private const string InfectedEnd = " FOUND";
    private static readonly TimeSpan LongestStep = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan LongestScan = TimeSpan.FromMinutes(4);

    public async Task<ScanResult> ScanAsync(Stream content, CancellationToken ct)
    {
        if (environment.IsDevelopment() && configuration.GetValue("VirusScan:Skip", false)) return ScanResult.Clean;
        if (configuration["VirusScan:Host"] is not { } host || string.IsNullOrWhiteSpace(host)) return ScanResult.Unavailable;
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            return Read(await AskAsync(host, content, limit));
        }
        catch (Exception problem) when (problem is IOException or SocketException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogError(problem, "Không quét được mã độc cho một tệp tải lên.");
            return ScanResult.Unavailable;
        }
    }

    private async Task<string> AskAsync(string host, Stream content, CancellationTokenSource limit)
    {
        limit.CancelAfter(LongestStep);
        using var client = new TcpClient();
        await client.ConnectAsync(host, configuration.GetValue("VirusScan:Port", UsualPort), limit.Token);
        var stream = client.GetStream();
        // Read from the start: clamd answers and hangs up in the middle of a file that is too large for it.
        var reply = ReadReplyAsync(stream, limit.Token);
        try
        {
            await SendAsync(stream, content, reply, limit);
        }
        catch (IOException) when (!limit.IsCancellationRequested)
        {
            // The connection is closed. The answer, if there is one, says why.
        }
        limit.CancelAfter(LongestScan);
        return await reply;
    }

    private static async Task SendAsync(NetworkStream stream, Stream content, Task<string> reply, CancellationTokenSource limit)
    {
        await stream.WriteAsync("zINSTREAM\0"u8.ToArray(), limit.Token);
        var part = new byte[sizeof(int) + PartLength];
        content.Position = 0;
        int length;
        do
        {
            length = await content.ReadAsync(part.AsMemory(sizeof(int)), limit.Token);
            BinaryPrimitives.WriteInt32BigEndian(part, length);
            await stream.WriteAsync(part.AsMemory(0, sizeof(int) + length), limit.Token);
            limit.CancelAfter(LongestStep);
        }
        while (length > 0 && !reply.IsCompleted);
    }

    private static async Task<string> ReadReplyAsync(NetworkStream stream, CancellationToken ct)
    {
        var bytes = new byte[LongestReply];
        var length = 0;
        while (length < bytes.Length && await stream.ReadAsync(bytes.AsMemory(length), ct) is var read and > 0)
        {
            length += read;
            if (bytes[length - 1] == 0) break;
        }
        return Encoding.UTF8.GetString(bytes, 0, length).TrimEnd('\0', '\n');
    }

    private ScanResult Read(string reply)
    {
        if (reply == "stream: OK") return ScanResult.Clean;
        // clamd reports a file that it did not search to the end as a find with this name.
        if (reply.Contains("size limit exceeded", StringComparison.OrdinalIgnoreCase) || reply.Contains("Heuristics.Limits.Exceeded"))
            return ScanResult.TooLarge;
        if (reply.EndsWith(InfectedEnd))
        {
            logger.LogWarning("Đã từ chối một tệp tải lên có mã độc: {Reply}", reply);
            return ScanResult.Infected;
        }
        logger.LogError("Dịch vụ quét mã độc trả lời không như mong đợi: {Reply}", reply);
        return ScanResult.Unavailable;
    }
}
