using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Engine.Shared.Infrastructure;

namespace GenHTTP.Engine.Boring.Infrastructure;

/// <summary>Builds a Boring server once the shared hosting layer has settled the configuration.</summary>
public sealed class ServerHost(EngineOptions? options = null) : Shared.Hosting.ServerHost
{
    protected override IServer Build(ServerConfiguration config, IHandler handler)
        => new Server(config, handler, options);
}
