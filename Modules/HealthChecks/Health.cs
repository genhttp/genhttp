using GenHTTP.Modules.HealthChecks.Concern;

namespace GenHTTP.Modules.HealthChecks;

/// <summary>
/// Provides liveness (<c>/healthz</c>) and readiness (<c>/ready</c>) check endpoints
/// suitable for Kubernetes and other orchestrators.
/// </summary>
public static class Health
{

    /// <summary>
    /// Creates a concern that exposes <c>/healthz</c> and <c>/ready</c> endpoints returning HTTP 200 OK by default.
    /// </summary>
    /// <returns>The builder to further configure the health check concern</returns>
    /// <example>
    /// <code>
    /// var health = Health.Create()
    ///                    .Readiness(() => AppStatus.Ready)
    ///                    .Liveness(() => !deadlocked);
    /// </code>
    /// </example>
    public static HealthConcernBuilder Create() => new();

    /// <summary>
    /// Creates a concern that exposes <c>/healthz</c> and a <c>/ready</c> endpoint
    /// evaluated by the given readiness predicate.
    /// </summary>
    /// <param name="check">Returns <c>true</c> when the application is ready to accept traffic</param>
    /// <returns>The builder to further configure the health check concern</returns>
    /// <example>
    /// <code>
    /// var health = Health.ReadyWhen(() => AppStatus.Ready);
    /// </code>
    /// </example>
    public static HealthConcernBuilder ReadyWhen(Func<bool> check) => Create().Readiness(check);

    /// <summary>
    /// Creates a concern that exposes <c>/healthz</c> and a <c>/ready</c> endpoint
    /// evaluated by the given asynchronous readiness predicate.
    /// </summary>
    /// <param name="check">Returns <c>true</c> when the application is ready to accept traffic</param>
    /// <returns>The builder to further configure the health check concern</returns>
    /// <example>
    /// <code>
    /// var health = Health.ReadyWhen(async () => await db.PingAsync());
    /// </code>
    /// </example>
    public static HealthConcernBuilder ReadyWhen(Func<ValueTask<bool>> check) => Create().Readiness(check);

}
