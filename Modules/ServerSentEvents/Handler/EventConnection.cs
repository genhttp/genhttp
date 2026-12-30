using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Conversion.Formatters;

namespace GenHTTP.Modules.ServerSentEvents.Handler;

public sealed class EventConnection : IEventConnection, IAsyncDisposable
{
    private const string NL = "\n";

    private static readonly Encoding Encoding = Encoding.UTF8;

    private static readonly ArrayPool<byte> Pool = ArrayPool<byte>.Shared;

    private static readonly JsonSerializerOptions DefaultSerialization = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    // Taken across each message, so the keep-alive cannot get in between
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    private readonly CancellationTokenSource _ended = new();

    private readonly IServer _server;

    private volatile bool _connected = true;

    private IDisposable? _keepAlive;

    private double _idleAfter;

    private long _lastWrite = Environment.TickCount64;

    #region Get-/Setters

    public IRequest Request { get; }

    public string? LastEventId { get; }

    public bool Connected => _connected;

    public CancellationToken Aborted => _ended.Token;

    /// <summary>
    /// The options used to serialize data to JSON or null, if the default should be used.
    /// </summary>
    public JsonSerializerOptions? Serialization { get; init; }

    private FormatterRegistry Formatters { get; }

    private Stream Target { get; }

    #endregion

    #region Initialization

    public EventConnection(IRequest request, string? lastEventId, Stream target, FormatterRegistry formatters)
    {
        Request = request;
        LastEventId = lastEventId;
        Target = target;

        Formatters = formatters;

        _server = request.Server;
    }

    #endregion

    #region Functionality

    public ValueTask<bool> CommentAsync(string comment) => SendAsync($": {comment}{NL}{NL}");

    public ValueTask<bool> DataAsync(string data, string? eventType = null, string? eventId = null)
    {
        var typeLine = (eventType != null) ? $"event: {eventType}{NL}" : null;

        var idLine = (eventId != null) ? $"id: {eventId}{NL}" : null;

        return SendAsync($"{typeLine}{idLine}data: {data}{NL}{NL}");
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Uses the resolver of the given options, applications without reflection need to provide a source generated one")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Uses the resolver of the given options, applications without reflection need to provide a source generated one")]
    public async ValueTask<bool> DataAsync<T>(T data, string? eventType = null, string? eventId = null)
    {
        if (data is null)
        {
            return await DataAsync(string.Empty, eventType, eventId);
        }

        var type = data.GetType();

        if (Formatters.CanHandle(type))
        {
            return await DataAsync(Formatters.Write(data, type) ?? string.Empty, eventType, eventId);
        }

        var buffer = new MemoryStream();

        await JsonSerializer.SerializeAsync(buffer, data, Serialization ?? DefaultSerialization);

        return await DataAsync(Encoding.GetString(buffer.ToArray()), eventType, eventId);
    }

    public async ValueTask<bool> RetryAsync(int milliseconds)
    {
        if (await SendAsync($"retry: {milliseconds}{NL}{NL}"))
        {
            Disconnect();
            return true;
        }

        return false;
    }

    private async ValueTask<bool> SendAsync(string message)
    {
        await _writeLock.WaitAsync();

        try
        {
            return await WriteAsync(message);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private async ValueTask<bool> WriteAsync(string message)
    {
        if (!Connected) return false;

        var length = Encoding.GetByteCount(message);

        var buffer = Pool.Rent(length);

        try
        {
            Encoding.GetBytes(message, 0, message.Length, buffer, 0);

            await Target.WriteAsync(buffer.AsMemory(0, length));

            await Target.FlushAsync();

            Volatile.Write(ref _lastWrite, Environment.TickCount64);

            return true;
        }
        catch (IOException)
        {
            Disconnect();
            return false;
        }
        finally
        {
            Pool.Return(buffer);
        }
    }

    private void Disconnect()
    {
        _connected = false;

        _ = _ended.CancelAsync();
    }

    #endregion

    #region Keep Alive

    /// <summary>
    /// Sends an empty comment whenever the connection is idle.
    /// </summary>
    internal void KeepAlive()
    {
        var heartbeat = _server.Heartbeat;

        if (heartbeat is null) return;

        _idleAfter = heartbeat.Interval.TotalMilliseconds / 4;

        _keepAlive = heartbeat.Subscribe(BeatAsync);
    }

    private async ValueTask<bool> BeatAsync()
    {
        if (!_server.Running)
        {
            Disconnect();
        }

        if (!Connected) return false;

        if (Environment.TickCount64 - Volatile.Read(ref _lastWrite) < _idleAfter)
        {
            return true;
        }

        if (!_writeLock.Wait(0))
        {
            return true;
        }

        try
        {
            return await WriteAsync($":{NL}{NL}");
        }
        catch
        {
            Disconnect();
            return false;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    #endregion

    #region IDisposable Support

    // The generator has ended, so nothing may reach the target from here on
    public async ValueTask DisposeAsync()
    {
        _keepAlive?.Dispose();

        await _writeLock.WaitAsync();

        Disconnect();

        _writeLock.Release();
    }

    #endregion

}
