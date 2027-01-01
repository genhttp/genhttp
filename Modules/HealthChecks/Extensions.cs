using GenHTTP.Api.Infrastructure;

using GenHTTP.Modules.HealthChecks.Concern;

namespace GenHTTP.Modules.HealthChecks;

/// <summary>
/// Extension methods to attach health and readiness checks to a server host.
/// </summary>
public static class Extensions
{

    /// <summary>
    /// Adds default <c>/healthz</c> and <c>/ready</c> endpoints returning HTTP 200 OK to the host.
    /// </summary>
    /// <param name="host">The host to add health checks to</param>
    /// <returns>The updated host</returns>
    public static IServerHost AddHealth(this IServerHost host) => host.Add(Health.Create());

    /// <summary>
    /// Adds <c>/healthz</c> and <c>/ready</c> endpoints to the host using the given readiness predicate.
    /// </summary>
    /// <param name="host">The host to add health checks to</param>
    /// <param name="check">Returns <c>true</c> when the application is ready to accept traffic</param>
    /// <returns>The updated host</returns>
    public static IServerHost AddHealth(this IServerHost host, Func<bool> check) => host.Add(Health.ReadyWhen(check));

    /// <summary>
    /// Adds <c>/healthz</c> and <c>/ready</c> endpoints to the host using the given asynchronous readiness predicate.
    /// </summary>
    /// <param name="host">The host to add health checks to</param>
    /// <param name="check">Returns <c>true</c> when the application is ready to accept traffic</param>
    /// <returns>The updated host</returns>
    public static IServerHost AddHealth(this IServerHost host, Func<ValueTask<bool>> check) => host.Add(Health.ReadyWhen(check));

    /// <summary>
    /// Adds the configured health check concern to the host.
    /// </summary>
    /// <param name="host">The host to add health checks to</param>
    /// <param name="health">The health check builder to attach</param>
    /// <returns>The updated host</returns>
    public static IServerHost AddHealth(this IServerHost host, HealthConcernBuilder health)
    {
        ArgumentNullException.ThrowIfNull(health);

        return host.Add(health);
    }

}
