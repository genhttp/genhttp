using System.Buffers;
using System.Diagnostics.Contracts;
using System.IO.Pipelines;
using System.Runtime.CompilerServices;
using System.Text;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Websockets.Protocol;
using GenHTTP.Modules.Websockets.Utils;

namespace GenHTTP.Modules.Websockets.Provider;

public sealed class WebsocketConnection : IReactiveConnection, IImperativeConnection, IAsyncDisposable
{
    private const string NothingToContinue = "Continuation frame without a message to continue";
    private const string MessageNotFinished = "New message started before the previous one was finished";
    private const string InvalidUtf8 = "Invalid UTF-8";

    private readonly IBufferWriter<byte> _writer;
    private readonly Stream _stream;
    private readonly PipeReader _pipeReader;

    // Taken across each write and its flush, unless the settings turn write synchronization off.
    private readonly SemaphoreSlim? _writeLock;

    // Cancelled once the client is gone or the handler has ended. The sink is the engine's again then, so every
    // later write throws.
    private readonly CancellationTokenSource _ended = new();

    private readonly Lock _endLock = new();

    private volatile bool _aborted;

    private readonly IServer _server;

    private IDisposable? _keepAlive;

    private bool _expectPong;

    // When the pending read started, or zero if the client is not waited for
    private long _waitingSince;

    private long _lastWrite = Environment.TickCount64, _lastPing;

    private SequencePosition _consumed;
    private SequencePosition _examined;

    // Start of the buffer returned by the most recent pipe read. While a segmented
    // message is being assembled, earlier frames are held as zero-copy slices into
    // the pipe buffer, so Examine() must keep "consumed" pinned here - consuming any
    // further would let the pipe recycle segments that are still referenced.
    private SequencePosition _bufferStart;

    private bool _skipFrameInit;
    private bool _keepPipeReaderBufferValid;
    private bool _pendingAdvance;

    // A data frame without FIN has been read and the continuation frame finishing its message has not
    private bool _inMessage;

    private WebsocketFrame _frame = null!;

    #region Get-/Setters

    public IRequest Request { get; }

    public ConnectionSettings Settings { get; }

    public CancellationToken Aborted => _ended.Token;

    #endregion

    #region Initialization

    public WebsocketConnection(IRequest request, IResponseSink sink, ConnectionSettings settings)
    {
        Request = request;
        Settings = settings;

        _server = request.Server;

        _writer = sink.Writer;
        _stream = sink.Stream;

        _writeLock = settings.SynchronizeWrites ? new SemaphoreSlim(1, 1) : null;

        _pipeReader = request.Upgrade();
    }

    #endregion

    #region Functionality

    public async ValueTask WriteAsync(ReadOnlyMemory<byte> payload, FrameType opcode = FrameType.Text, bool fin = true, bool flush = true, CancellationToken token = default)
    {
        if (_writeLock is not null) await _writeLock.WaitAsync(token);

        try
        {
            BeginWrite();
            Frame.Write(_writer, payload, opcode: (byte)opcode, fin);
            if (flush) await _stream.FlushAsync(OrAborted(token));
        }
        finally
        {
            _writeLock?.Release();
        }
    }

    public async ValueTask PingAsync(bool flush = true, CancellationToken token = default)
    {
        if (_writeLock is not null) await _writeLock.WaitAsync(token);

        try
        {
            BeginWrite();
            Frame.WritePing(_writer);
            if (flush) await _stream.FlushAsync(OrAborted(token));
        }
        finally
        {
            _writeLock?.Release();
        }
    }

    public async ValueTask PongAsync(ReadOnlyMemory<byte> payload, bool flush = true, CancellationToken token = default)
    {
        if (_writeLock is not null) await _writeLock.WaitAsync(token);

        try
        {
            BeginWrite();
            Frame.WritePong(_writer, payload);
            if (flush) await _stream.FlushAsync(OrAborted(token));
        }
        finally
        {
            _writeLock?.Release();
        }
    }

    public async ValueTask PongAsync(string payload, bool flush = true, CancellationToken token = default)
    {
        await PongAsync(Encoding.UTF8.GetBytes(payload), flush, token);
    }

    public async ValueTask PongAsync(bool flush = true, CancellationToken token = default)
    {
        await PongAsync(ReadOnlyMemory<byte>.Empty, flush, token);
    }

    public async ValueTask CloseAsync(string? reason = null, ushort statusCode = 1000, bool flush = true, CancellationToken token = default)
    {
        if (_writeLock is not null) await _writeLock.WaitAsync(token);

        try
        {
            if (_aborted) return;

            BeginWrite();
            Frame.WriteClose(_writer, reason, statusCode);
            if (flush) await _stream.FlushAsync(OrAborted(token));
        }
        catch (IOException) when (!_ended.IsCancellationRequested)
        {
            Abort();
        }
        finally
        {
            _writeLock?.Release();
        }
    }

    public async ValueTask FlushAsync(CancellationToken token = default)
    {
        if (_writeLock is not null) await _writeLock.WaitAsync(token);

        try
        {
            BeginWrite();
            await _stream.FlushAsync(OrAborted(token));
        }
        finally
        {
            _writeLock?.Release();
        }
    }

    private void BeginWrite()
    {
        if (_ended.IsCancellationRequested)
        {
            throw new ConnectionClosedException();
        }

        Volatile.Write(ref _lastWrite, Environment.TickCount64);
    }

    // Releases a write that is stuck as soon as the client turns out to be gone
    private CancellationToken OrAborted(CancellationToken token) => token.CanBeCanceled ? token : _ended.Token;

    public async ValueTask<IWebsocketFrame> ReadFrameAsync(CancellationToken token = default)
    {
        if (_aborted)
        {
            return new WebsocketFrame(this, FrameType.Close);
        }

        Advance();

        if (Settings.HandleContinuationFramesManually)
        {
            return await ReadFrameSegmentAsync(isFirstFrame: true, token: token);
        }

        return await ReadSegmentedFrameAsync(token);
    }

    public bool TryReadFrame(out IWebsocketFrame frame)
    {
        Advance();

        if (_skipFrameInit)
        {
            // A message interrupted by a control frame is completed by ReadFrameAsync, which reassembles it
            frame = default!;
            return false;
        }

        if (!_pipeReader.TryRead(out var result))
        {
            frame = default!;
            return false;
        }

        _bufferStart = result.Buffer.Start;

        // Reached when the stream closed after a prior ReadAsync already saw EOF.
        // Returning true with a Close frame lets the caller's drain loop terminate
        // naturally without needing a further ReadFrameAsync call.
        if (result.Buffer.Length == 0 && result.IsCompleted)
        {
            var end = result.Buffer.End;
            _pipeReader.AdvanceTo(end, end);
            _consumed = end;
            _examined = end;
            frame = new WebsocketFrame(this, FrameType.Close);
            return true;
        }

        var currentSequence = result.Buffer;

        if (!Settings.HandleContinuationFramesManually && StartsFragmentedMessage(currentSequence))
        {
            // Left in the pipe for ReadFrameAsync, which reassembles the message. It is not decoded here,
            // as decoding unmasks the payload in place.
            _pipeReader.AdvanceTo(result.Buffer.Start);
            _consumed = result.Buffer.Start;
            _examined = result.Buffer.Start;
            frame = default!;
            return false;
        }

        var decoded = Frame.Decode(this, ref currentSequence, Settings.MaxFrameSize, out var consumed, out var examined);
        _consumed = consumed;
        _examined = examined;

        if (decoded.IsError(out var error) && error.ErrorType == FrameErrorType.Incomplete)
        {
            // Not a complete frame yet; keep all data and mark all as examined so
            // the next ReadAsync waits for new data rather than returning immediately.
            _pipeReader.AdvanceTo(result.Buffer.Start, result.Buffer.End);
            frame = default!;
            return false;
        }

        decoded = CheckSequence(decoded);

        if (Settings.AllocateFrameData)
        {
            decoded.SetCachedData();
        }

        _pendingAdvance = true;
        frame = decoded;
        return true;
    }

    private async ValueTask<WebsocketFrame> ReadSegmentedFrameAsync(CancellationToken token = default)
    {
        var faulted = false;

        try
        {
            if (!_skipFrameInit) // When picking up an ongoing segmented frame after being interrupted by a Ping/Pong
            {
                _frame = await ReadFrameSegmentAsync(isFirstFrame: true, token);

                if (_frame.Fin) // Hot Path
                {
                    return _frame;
                }

                _frame.IsSegmented = true;
                _frame.Segments = [_frame.Memory];
            }
            else
            {
                _skipFrameInit = false;
            }

            // Cold path, segmented.
            while (Request.Server.Running)
            {
                Examine();

                // Read the next frame
                var nextFrame = await ReadFrameSegmentAsync(isFirstFrame: false, token);

                if (IsErrorFrame(nextFrame))
                {
                    // Return the error frame, disregard all the possible segment frames collected so far.
                    return nextFrame;
                }

                if (IsControlFrame(nextFrame))
                {
                    if (nextFrame.Type == FrameType.Close)
                    {
                        return nextFrame;
                    }

                    _keepPipeReaderBufferValid = true;
                    _skipFrameInit = true;
                    return nextFrame;
                }

                if (_frame.Segments is null) // This SHOULD be impossible to happen
                {
                    throw new InvalidOperationException("Existing frame does not contain segments to append to");
                }

                _frame.Segments.Add(nextFrame.Memory);

                // If the received frame is FIN=1, merge all the SegmentedRawData into RawData
                if (nextFrame.Fin)
                {
                    _frame.Memory = SequenceUtils.ConcatSequences(_frame.Segments);

                    if (_frame.Type == FrameType.Text && !Frame.IsValidUtf8(_frame.Memory))
                    {
                        return new WebsocketFrame(this, new FrameError(InvalidUtf8, FrameErrorType.InvalidUtf8));
                    }

                    return _frame;
                }
            }

            return new WebsocketFrame(this, new FrameError("Unable to receive or assemble the segmented frame.", FrameErrorType.UndefinedBehavior));
        }
        catch
        {
            faulted = true;
            throw;
        }
        finally
        {
            // a read that threw left _frame at the previous frame (or none), whose buffer is no longer ours
            if (Settings.AllocateFrameData && !faulted)
            {
                _frame.SetCachedData();
            }
        }
    }

    /// <summary>
    /// Slice the read data to not include the already examined bytes.
    /// </summary>
    private async ValueTask<WebsocketFrame> ReadFrameSegmentAsync(bool isFirstFrame = true, CancellationToken token = default)
    {
        // Aux var to solve issue when TCP fragmentation meets frame segmentation,
        // need to keep the original _examined to not slice further in case of TCP fragmentation
        var innerExamined = _examined;

        while (Request.Server.Running)
        {
            Volatile.Write(ref _waitingSince, Environment.TickCount64);

            var result = await _pipeReader.ReadAsync(token);

            Volatile.Write(ref _waitingSince, 0);

            if (_aborted)
            {
                return new WebsocketFrame(this, FrameType.Close);
            }

            _bufferStart = result.Buffer.Start;

            if (result.IsCanceled)
            {
                return new WebsocketFrame(this, frameError: new FrameError(FrameError.ReadCanceled, FrameErrorType.Canceled));
            }

            if (result.Buffer.Length == 0 && result.IsCompleted) // Clean EOF: no more data, reader completed
            {
                var end = result.Buffer.End;
                _pipeReader.AdvanceTo(end, end);
                _consumed = end;
                _examined = end;
                return new WebsocketFrame(this, FrameType.Close);
            }

            var currentSequence = !isFirstFrame
                ? result.Buffer.Slice(innerExamined)
                : result.Buffer;

            var frame = Frame.Decode(this, ref currentSequence, Settings.MaxFrameSize, out var consumed, out var examined);
            _consumed = consumed;
            _examined = examined;

            // Need more data for a complete frame
            if (frame.IsError(out var error) && error.ErrorType == FrameErrorType.Incomplete)
            {
                if (result.IsCompleted)
                {
                    // Advance the reader to the end, it is completed and there is no more data
                    // The partial data of the request is therefore discarded

                    // Dev note: Should we eventually still give the user the partial data received?
                    var end = currentSequence.End;
                    _pipeReader.AdvanceTo(end, end);
                    _consumed = end;
                    _examined = end;

                    return new WebsocketFrame(this, frameError: new FrameError(FrameError.UnexpectedEndOfStream, FrameErrorType.IncompleteForever));
                }

                // Advance examined portion to ensure the PipeReader reads new data in case of incomplete request.
                // Consumed should remain at buffer start until Consume() is called to keep data valid
                Examine();

                continue; // read more data
            }

            // Any other frame (including other errors)
            _pendingAdvance = true;
            return CheckSequence(frame);
        }

        throw new InvalidOperationException("Server has been stopped");
    }

    // RFC 6455 5.4: a continuation frame continues the message in progress, and a new message waits for it to finish
    private WebsocketFrame CheckSequence(WebsocketFrame frame)
    {
        switch (frame.Type)
        {
            case FrameType.Continue:
                if (!_inMessage)
                {
                    return new WebsocketFrame(this, new FrameError(NothingToContinue, FrameErrorType.InvalidContinuation));
                }

                _inMessage = !frame.Fin;
                return frame;

            case FrameType.Text or FrameType.Binary:
                if (_inMessage)
                {
                    return new WebsocketFrame(this, new FrameError(MessageNotFinished, FrameErrorType.InvalidContinuation));
                }

                _inMessage = !frame.Fin;
                return frame;

            default:
                return frame;
        }
    }

    private void Examine()
    {
        _pipeReader.AdvanceTo(_bufferStart, _examined);
    }

    private void Consume()
    {
        _pipeReader.AdvanceTo(_consumed, _examined);
    }

    private void Advance()
    {
        if (!_pendingAdvance) return;

        _pendingAdvance = false;

        if (_keepPipeReaderBufferValid)
        {
            Examine();
            _keepPipeReaderBufferValid = false;
            return;
        }

        Consume();
    }

    #endregion

    #region Keep Alive

    /// <summary>
    /// Pings the client whenever the connection is idle and aborts the connection once the client is gone.
    /// </summary>
    /// <param name="expectPong">Whether a client that does not answer is considered to be gone, which requires that frames are read continuously</param>
    internal void KeepAlive(bool expectPong)
    {
        if (!Settings.KeepAlive || _writeLock is null) return;

        _expectPong = expectPong;

        _keepAlive = _server.Heartbeat.Subscribe(BeatAsync);
    }

    private async ValueTask<bool> BeatAsync()
    {
        var waitingSince = _expectPong ? Volatile.Read(ref _waitingSince) : 0;

        // Still the same read as when the last ping was sent, so there was no pong nor anything else. With no read
        // pending, the handler is busy and the pong may just not have been read yet.
        var unanswered = waitingSince != 0 && waitingSince < _lastPing;

        if (unanswered || !_server.Running)
        {
            Abort();
            return false;
        }

        var now = Environment.TickCount64;

        var lastActivity = Volatile.Read(ref _lastWrite);

        if (waitingSince != 0)
        {
            lastActivity = Math.Min(lastActivity, waitingSince);
        }

        if (now - lastActivity < _server.Heartbeat.Interval.TotalMilliseconds / 4)
        {
            return true;
        }

        if (!_writeLock!.Wait(0))
        {
            return true;
        }

        try
        {
            if (_ended.IsCancellationRequested) return false;

            _lastPing = now;

            Frame.WritePing(_writer);
            await _stream.FlushAsync(_ended.Token);

            return true;
        }
        catch
        {
            Abort();
            return false;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Releases pending reads and writes as the client is gone. From now on, only close frames are read.
    /// </summary>
    internal void Abort()
    {
        lock (_endLock)
        {
            if (_ended.IsCancellationRequested) return;

            _aborted = true;

            _ = _ended.CancelAsync();

            _pipeReader.CancelPendingRead();
        }
    }

    /// <summary>
    /// Lets the engine know that there is nobody left to send anything to.
    /// </summary>
    internal void ThrowIfAborted()
    {
        if (_aborted)
        {
            throw new ConnectionClosedException();
        }
    }

    #endregion

    #region Private Static Inline Helpers

    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsErrorFrame(WebsocketFrame frame) => frame.Type == FrameType.Error;

    // A Text or Binary frame without FIN, read from its first header byte
    private static bool StartsFragmentedMessage(in ReadOnlySequence<byte> buffer)
    {
        var reader = new SequenceReader<byte>(buffer);

        return reader.TryPeek(out var b0) && (b0 & 0x80) == 0 && (b0 & 0x0F) is 0x1 or 0x2;
    }

    [Pure]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsControlFrame(WebsocketFrame frame)
    {
        return frame.Type switch
        {
            FrameType.Close => true,
            FrameType.Ping => true,
            FrameType.Pong => true,
            _ => false
        };
    }

    #endregion

    #region Disposable Pattern

    // The handler has ended. A write in flight finishes first, under the lock, and every one after it is refused rather
    // than reaching a sink the engine may already have given to another connection.
    public async ValueTask DisposeAsync()
    {
        _keepAlive?.Dispose();

        if (_writeLock is not null)
        {
            await _writeLock.WaitAsync();
        }

        lock (_endLock)
        {
            _ = _ended.CancelAsync();
        }

        _writeLock?.Release();

        await _pipeReader.CompleteAsync();
    }

    #endregion

}
