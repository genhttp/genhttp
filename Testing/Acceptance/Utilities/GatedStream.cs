namespace GenHTTP.Testing.Acceptance.Utilities;

/// <summary>
/// A slow source: yields its first part, then waits for the client
/// to receive something before it yields the rest.
/// </summary>
public sealed class GatedStream(byte[] first, byte[] rest) : Stream
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _position;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>
    /// Sends the request and returns the body, asserting that it began
    /// to arrive while the source was still waiting.
    /// </summary>
    public async Task<byte[]> ReceiveAsync(HttpRequestMessage request)
    {
        try
        {
            using var client = TestHost.GetClient();

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead).WaitAsync(Timeout);

            await using var body = await response.Content.ReadAsStreamAsync();

            var buffer = new byte[4096];

            var read = await body.ReadAsync(buffer).AsTask().WaitAsync(Timeout);

            Assert.IsGreaterThan(0, read);

            _released.TrySetResult();

            using var received = new MemoryStream();

            received.Write(buffer, 0, read);

            await body.CopyToAsync(received);

            return received.ToArray();
        }
        finally
        {
            _released.TrySetResult();
        }
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_position == first.Length)
        {
            await _released.Task.WaitAsync(cancellationToken);
        }

        var source = _position < first.Length ? first.AsMemory(_position) : rest.AsMemory(_position - first.Length);

        var count = Math.Min(buffer.Length, source.Length);

        source[..count].CopyTo(buffer);

        _position += count;

        return count;
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Flush() { }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

}
