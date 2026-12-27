using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Fms.Api.Tests;

/// <summary>Speaks the INSTREAM command of ClamAV on a port of its own. The content of a file decides about the answer.</summary>
internal sealed class FakeClamd : IDisposable
{
    internal const string Virus = "[test virus]";
    internal const string NotSearchedToTheEnd = "[test limit]";
    internal const string Broken = "[test failure]";
    internal const string NoAnswer = "[test hang-up]";
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly int longest;

    internal FakeClamd(int longest = int.MaxValue)
    {
        this.longest = longest;
        listener.Start();
        _ = ServeAsync();
    }

    internal int Port => ((IPEndPoint)listener.LocalEndpoint).Port;

    internal Dictionary<string, string> Settings => new() { ["VirusScan:Host"] = "127.0.0.1", ["VirusScan:Port"] = $"{Port}" };

    public void Dispose() => listener.Dispose();

    private async Task ServeAsync()
    {
        try
        {
            while (true) _ = AnswerAsync(await listener.AcceptTcpClientAsync());
        }
        catch (Exception end) when (end is SocketException or ObjectDisposedException)
        {
            // The test is over.
        }
    }

    private async Task AnswerAsync(TcpClient client)
    {
        using (client)
        {
            var stream = client.GetStream();
            var command = new byte["zINSTREAM\0".Length];
            await stream.ReadExactlyAsync(command);
            var answer = Encoding.ASCII.GetString(command) == "zINSTREAM\0" ? await SearchAsync(stream) : "UNKNOWN COMMAND";
            if (answer is not null) await stream.WriteAsync(Encoding.ASCII.GetBytes(answer + '\0'));
        }
    }

    private async Task<string?> SearchAsync(NetworkStream stream)
    {
        using var content = new MemoryStream();
        var size = new byte[sizeof(int)];
        while (true)
        {
            await stream.ReadExactlyAsync(size);
            var length = BinaryPrimitives.ReadInt32BigEndian(size);
            if (length == 0) break;
            if (content.Length + length > longest) return "INSTREAM size limit exceeded. ERROR";
            var part = new byte[length];
            await stream.ReadExactlyAsync(part);
            content.Write(part);
        }
        var text = Encoding.Latin1.GetString(content.ToArray());
        return text.Contains(Virus) ? "stream: Test.Virus FOUND"
            : text.Contains(NotSearchedToTheEnd) ? "stream: Heuristics.Limits.Exceeded.MaxFileSize FOUND"
            : text.Contains(Broken) ? "stream: Can't allocate memory ERROR"
            : text.Contains(NoAnswer) ? null
            : "stream: OK";
    }
}
