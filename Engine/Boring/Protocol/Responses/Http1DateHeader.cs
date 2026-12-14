using System.Runtime.CompilerServices;

namespace GenHTTP.Engine.Boring.Protocol.Responses;

/// <summary>The Date header line, held per thread and rebuilt once a second.</summary>
// Not Shared's DateHeader, which formats into one static buffer: a race across the thread pool's threads.
internal static class Http1DateHeader
{
    [ThreadStatic]
    private static byte[]? _buffer; // "Date: " (6) + RFC1123 (29) + CRLF (2)

    [ThreadStatic]
    private static long _second;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // The Date header, formatted at most once a second per thread.
    public static ReadOnlyMemory<byte> Get() => Get(DateTime.UtcNow);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    // The same at a given time, so a test can move the clock on.
    internal static ReadOnlyMemory<byte> Get(DateTime now)
    {
        var buffer = _buffer;

        if (buffer is null)
        {
            buffer = _buffer = new byte[6 + 29 + 2];
            _second = -1;
        }

        // Whole seconds: DateTime.Second repeats every minute, and a thread idle for whole minutes would keep a stale date.
        var second = now.Ticks / TimeSpan.TicksPerSecond;

        if (second != _second)
        {
            _second = second;

            "Date: "u8.CopyTo(buffer);
            now.TryFormat(buffer.AsSpan(6), out _, "r");
            "\r\n"u8.CopyTo(buffer.AsSpan(35));
        }

        return buffer;
    }

}
