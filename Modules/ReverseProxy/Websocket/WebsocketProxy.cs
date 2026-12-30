using System.Net.Sockets;
using System.Security.Authentication;

using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Websockets.Provider;

namespace GenHTTP.Modules.ReverseProxy.Websocket;

public sealed class WebsocketProxy(string upstream) : IHandler
{
    private const int ConnectionTimeout = 100_000; // same as HttpClient
    
    #region Functionality

    public ValueTask PrepareAsync(IServer server) => ValueTask.CompletedTask;

    public async ValueTask<IResponse?> HandleAsync(IRequest request)
    {
        var upstreamConnection = new RawWebsocketConnection(upstream);

        using var upgradeCts = new CancellationTokenSource(ConnectionTimeout);

        try
        {
            await upstreamConnection.InitializeStream(upgradeCts.Token);

            await upstreamConnection.TryUpgrade(request, token: upgradeCts.Token);

            var websocketHandler = new WebsocketHandler(r => new WebsocketTunnelContent(r, upstreamConnection));

            return await websocketHandler.HandleAsync(request);
        }
        catch (Exception e)
        {
            await upstreamConnection.DisposeAsync();

            if (e is ProviderException)
            {
                throw;
            }

            throw e switch
            {
                OperationCanceledException => new ProviderException(ResponseStatus.GatewayTimeout, "Connection to the upstream host timed out.", e),
                SocketException or IOException or AuthenticationException => new ProviderException(ResponseStatus.BadGateway, "Unable to connect to the upstream host.", e),
                _ => new InvalidOperationException("Failed to upgrade upstream.", e)
            };
        }
    }

    #endregion
    
}
