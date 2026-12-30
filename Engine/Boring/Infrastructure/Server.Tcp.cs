using Microsoft.Extensions.Logging;

using BoringServerConfig = global::Boring.ServerConfig;
using BoringTcpOptions = global::Boring.TcpOptions;

namespace GenHTTP.Engine.Boring.Infrastructure;

/// <summary>The TCP listeners, which carry HTTP/1.1.</summary>
public sealed partial class Server
{
    // The engine's tuning, and a listener per bound port, the first binding's port first.
    private BoringServerConfig BuildServerConfig()
    {
        var ports = _endPoints.Select(e => e.Port).ToArray();

        return new BoringServerConfig
        {
            ReactorCount = _engineOptions.Reactor.ReactorCount,
            RecvBufferSize = _engineOptions.Reactor.RecvBufferSize,
            MaxEventsPerWait = _engineOptions.Reactor.MaxEventsPerWait,

            DualStack = _dualStack,

            OnError = ReportError,

            Tcp = new BoringTcpOptions
            {
                Port = ports[0],
                ExtraPorts = ports[1..],
                Address = _address,

                ListenBacklog = _engineOptions.Tcp.ListenBacklog,
                WriteSlabSize = _engineOptions.Tcp.WriteSlabSize,

                // Set explicitly, because Boring defaults both to 60s and this listener carries upgraded connections too:
                // inheriting that would start closing idle websockets.
                ReadTimeoutMs = _engineOptions.Tcp.ReadTimeoutMs,
                SendTimeoutMs = _engineOptions.Tcp.SendTimeoutMs,
            },
        };
    }

    // What a handler threw past the HTTP layer, such as a body that failed after its headers went out, and Boring's own
    // faults.
    private void ReportError(Exception error)
        => _logger.LogError(error, "A connection ended with an error");
}
