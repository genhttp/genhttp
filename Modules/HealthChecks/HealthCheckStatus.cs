namespace GenHTTP.Modules.HealthChecks;

/// <summary>
/// Represents the outcome of a health or readiness probe.
/// </summary>
public enum HealthCheckStatus
{

    /// <summary>
    /// The probe succeeded and the application is healthy.
    /// </summary>
    Healthy,

    /// <summary>
    /// The probe succeeded with reduced capability.
    /// </summary>
    Degraded,

    /// <summary>
    /// The probe failed and the application is unhealthy or not ready.
    /// </summary>
    Unhealthy

}
