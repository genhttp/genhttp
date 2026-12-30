using System.Diagnostics;

using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;

using GenHTTP.Engine.Boring.Infrastructure.Endpoints;
using GenHTTP.Engine.Boring.Protocol.Drivers.Tcp;
using GenHTTP.Engine.Shared.Infrastructure;
using GenHTTP.Engine.Shared.Types;

using global::Boring.Tls;

using Microsoft.Extensions.Logging;

using BoringServer = global::Boring.Server;
using BoringConnection = global::Boring.TcpConnection;
using IPAddress = System.Net.IPAddress;

namespace GenHTTP.Engine.Boring.Infrastructure;

/// <summary>The server: maps the bindings onto one Boring server, starts it and stops it again.</summary>
public sealed partial class Server : IServer
{
    private readonly ServerConfiguration _serverConfiguration;

    private readonly EndPoint[] _endPoints;

    private readonly bool _dualStack;

    private readonly IPAddress? _address;

    private readonly EngineOptions _engineOptions;

    private readonly ILogger _logger;

    private BoringServer? _server;

    // The TLS service of each secure port that has a certificate, by port; read by every connection.
    private Dictionary<ushort, TlsService>? _tlsServices;

    #region Get-/Setters

    public ServerEngine ServerEngine => ServerEngine.Boring;

    public string Version { get; } = typeof(Server).Assembly.GetName().Version?.ToString() ?? "0.1";

    public bool Running { get; private set; }

    public bool Development => _serverConfiguration.DevelopmentMode;

    public IPropertyBag Properties { get; } = new PropertyBag();

    public ILoggerFactory Logging => _serverConfiguration.Logging;

    public IEndPointCollection EndPoints { get; }

    public IHandler Handler { get; }

    #endregion

    #region Initialization

    // Settles everything the bindings decide, so StartAsync only has to act on it.
    internal Server(ServerConfiguration serverConfiguration, IHandler handler, EngineOptions? options = null)
    {
        Handler = handler;

        _serverConfiguration = serverConfiguration;
        _engineOptions = options ?? EngineOptions.Default;
        _logger = serverConfiguration.Logging.CreateLogger<Server>();
        _endPoints = MapEndPoints(serverConfiguration);
        _dualStack = _endPoints[0].DualStack;
        _address = ListenAddress(_endPoints[0]);

        EndPoints = new EndPointCollection(_endPoints);
    }

    #endregion

    #region Functionality

    // Starts serving. A port another server serves already, or a certificate that cannot be loaded, fails the start before
    // anything listens.
    public async ValueTask StartAsync()
    {
        await PrepareHandlerAsync();

        var config = BuildServerConfig();

        var tlsServices = StartTlsServices();

        WarnAboutValidatorGaps();

        var server = new BoringServer(config) { TcpHandle = HandleAsync };

        try
        {
            await ProbePortsAsync(config);

            _tlsServices = tlsServices;

            // Before the listeners open: a connection's requests are served while the server runs.
            Running = true;

            server.Start();
        }
        catch
        {
            Running = false;

            _tlsServices = null;

            DisposeTlsServices(tlsServices);

            throw;
        }

        _server = server;

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Listening on {Address}:{Port} ({Settings})", _endPoints[0].Address, _endPoints[0].Port, DescribeSettings());
        }
    }

    // One accepted connection, on the thread pool, for its whole life.
    private Task HandleAsync(BoringConnection connection)
    {
        var endPoint = EndPointFor(connection.ListenerPort);

        TlsService? tls = null;

        if (endPoint.Secure && (_tlsServices == null || !_tlsServices.TryGetValue(connection.ListenerPort, out tls)))
        {
            // A secure port without a certificate refuses its handshakes: returning closes the connection.
            return Task.CompletedTask;
        }

        return TcpDriver.HandleAsync(this, endPoint, connection, tls);
    }

    // Turns the bindings into endpoints, refusing the combinations this engine cannot serve.
    private static EndPoint[] MapEndPoints(ServerConfiguration config)
    {
        var mapped = config.EndPoints.Select(Map).ToArray();

        var duplicate = mapped.GroupBy(e => e.Port).FirstOrDefault(g => g.Count() > 1);

        if (duplicate != null)
        {
            throw new NotSupportedException(
                $"Port {duplicate.Key} was bound {duplicate.Count()} times. A connection is matched to its endpoint "
                + "by the port it arrived on, so each port carries one endpoint.");
        }

        foreach (var endPoint in mapped.OfType<SecureEndPoint>())
        {
            if (endPoint.RequireClientCertificate && endPoint.ClientCaPath is null && endPoint.ClientCaPem is null)
            {
                throw new NotSupportedException(
                    $"Port {endPoint.Port} requires a client certificate but names nothing to validate one against. "
                    + $"Pass an {nameof(IMutualTlsValidator)} to Bind with ClientCaPath or ClientCaPem set, or leave "
                    + "RequireCertificate false to let the connection in and decide in the handler.");
            }
        }

        var dualStack = mapped[0].DualStack;

        if (mapped.Any(e => e.DualStack != dualStack))
        {
            var disagreeing = mapped.Where(e => e.DualStack != dualStack).Select(e => e.Port);

            throw new NotSupportedException(
                $"The Boring engine binds every endpoint with one dual-stack mode, taken from the first one bound "
                + $"(port {mapped[0].Port}, DualStack = {dualStack}). These ask for the other: {string.Join(", ", disagreeing)}.");
        }

        var address = ListenAddress(mapped[0]);

        if (mapped.Any(e => !Equals(ListenAddress(e), address)))
        {
            var disagreeing = mapped.Where(e => !Equals(ListenAddress(e), address)).Select(e => e.Port);

            throw new NotSupportedException(
                $"The Boring engine binds every endpoint to one address, taken from the first one bound "
                + $"(port {mapped[0].Port}, {address?.ToString() ?? "any address"}). These name another: {string.Join(", ", disagreeing)}.");
        }

        return mapped;
    }

    // The address Boring binds for an endpoint. None for any IPv4 address, so that the dual-stack mode picks 0.0.0.0 or
    // ::, as the other engines do with IPAddress.Any; the binding's own address otherwise.
    private static IPAddress? ListenAddress(EndPoint endPoint)
        => endPoint.Address is null || endPoint.Address.Equals(IPAddress.Any) ? null : endPoint.Address;

    // One binding as an endpoint: a certificate is what makes it a secure one. HTTP/1.1 is all this engine serves.
    private static EndPoint Map(EndPointConfiguration endPoint)
    {
        if (!Protocols.Validate(endPoint).HasFlag(HttpProtocols.Http1))
        {
            throw new NotSupportedException("The Boring engine does only support HTTP/1.1");
        }

        var security = endPoint.Security;

        return security != null
            ? new SecureEndPoint(endPoint.Address, endPoint.Port, endPoint.DualStack, HttpProtocols.Http1, security)
            : new InsecureEndPoint(endPoint.Address, endPoint.Port, endPoint.DualStack, HttpProtocols.Http1);
    }

    // The endpoint a connection arrived on. A scan, since a server binds a handful.
    private EndPoint EndPointFor(ushort port)
    {
        foreach (var endPoint in _endPoints)
        {
            if (endPoint.Port == port)
            {
                return endPoint;
            }
        }

        throw new InvalidOperationException($"A connection arrived on port {port}, which no endpoint is bound to.");
    }

    // Warms the handler chain before any connection can reach it; logs rather than throws.
    private async ValueTask PrepareHandlerAsync()
    {
        try
        {
            var start = Stopwatch.GetTimestamp();

            await Handler.PrepareAsync(this);

            var elapsed = Stopwatch.GetElapsedTime(start);

            _logger.LogInformation("Prepared handlers in {ElapsedMs:0.##} ms", elapsed.TotalMilliseconds);
        }
        catch (Exception e)
        {
            _logger.LogCritical(e, "Failed to prepare the handler chain");
        }
    }

    // The one-line summary logged once the server is up.
    private string DescribeSettings()
        => $"Boring, h1 on {string.Join(" ", _endPoints.Select(e => e.Port).Order())}, TLS on {SecureEndPoints.Count()}"
           + (MutualTlsConfigured ? ", mTLS" : string.Empty)
           + $", DualStack: {_dualStack}, Reactors: {_engineOptions.Reactor.ReactorCount}";

    #endregion

    #region IDisposable Support

    // Stops accepting, ends every connection and waits for their requests to finish, then frees the TLS contexts, which no
    // handshake may outlive.
    public async ValueTask DisposeAsync()
    {
        Running = false;

        var server = _server;
        var tlsServices = _tlsServices;

        _server = null;
        _tlsServices = null;

        if (server is not null)
        {
            _logger.LogInformation("Stopping the Boring engine ...");

            await Task.Run(server.Stop);
        }

        DisposeTlsServices(tlsServices);

        if (server is not null)
        {
            _logger.LogInformation("Stopped the Boring engine");
        }
    }

    private static void DisposeTlsServices(Dictionary<ushort, TlsService>? tlsServices)
    {
        if (tlsServices is null)
        {
            return;
        }

        foreach (var service in tlsServices.Values)
        {
            service.Dispose();
        }
    }

    #endregion

}
