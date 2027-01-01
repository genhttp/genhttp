namespace GenHTTP.Modules.DependencyInjection;

/// <summary>
/// Provides health and readiness check endpoints backed by <c>Microsoft.Extensions.Diagnostics.HealthChecks</c>.
/// </summary>
public static class DependentHealth
{

    /// <summary>
    /// Creates a health check concern builder that resolves <c>HealthCheckService</c> from the
    /// configured dependency injection container.
    /// </summary>
    /// <remarks>
    /// When building a standalone <c>ServiceCollection</c>, ensure both <c>services.AddLogging()</c>
    /// and <c>services.AddHealthChecks()</c> have been called, as <c>DefaultHealthCheckService</c>
    /// requires <c>ILogger&lt;DefaultHealthCheckService&gt;</c>.
    /// </remarks>
    /// <returns>The builder to further configure the dependent health check concern</returns>
    /// <example>
    /// <code>
    /// var health = DependentHealth.Create()
    ///                             .Readiness(r => r.Tags.Contains("ready"))
    ///                             .Liveness(r => r.Tags.Contains("live"));
    /// </code>
    /// </example>
    public static DependentHealthConcernBuilder Create() => new();

}
