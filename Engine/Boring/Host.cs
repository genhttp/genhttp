using GenHTTP.Api.Infrastructure;

using GenHTTP.Engine.Boring.Infrastructure;

namespace GenHTTP.Engine.Boring;

/// <summary>Entry point for a server host running on the Boring engine.</summary>
public static class Host
{

    /// <summary>
    /// Provides a new server host that runs on the Boring engine: epoll on Linux, with a few reactor
    /// threads that only wait and accept, and every request served on the .NET thread pool.
    /// </summary>
    /// <param name="options">How the engine itself is tuned, beneath what the bindings decide</param>
    /// <returns>The host which can be used to run a server instance</returns>
    /// <example>
    /// <code>
    /// await Host.Create()
    ///           .Handler(app)
    ///           .Defaults()
    ///           .RunAsync();
    /// </code>
    /// </example>
    public static IServerHost Create(EngineOptions? options = null) => new ServerHost(options);

}
