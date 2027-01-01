using GenHTTP.Api.Content;
using GenHTTP.Modules.HealthChecks;
using GenHTTP.Modules.HealthChecks.Concern;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GenHTTP.Modules.DependencyInjection;

/// <summary>
/// Builds a <see cref="HealthConcern"/> backed by <see cref="HealthCheckService"/> from dependency injection.
/// </summary>
public sealed class DependentHealthConcernBuilder : IConcernBuilder
{
    private Func<HealthCheckRegistration, bool>? _readinessPredicate;

    private Func<HealthCheckRegistration, bool>? _livenessPredicate;

    private string _livenessPath = "healthz";

    private string _readinessPath = "ready";

    #region Functionality

    /// <summary>
    /// Filters the registered health checks executed for the readiness endpoint.
    /// </summary>
    /// <param name="predicate">Predicate selecting which checks belong to readiness</param>
    /// <returns>The builder instance</returns>
    public DependentHealthConcernBuilder Readiness(Func<HealthCheckRegistration, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        _readinessPredicate = predicate;

        return this;
    }

    /// <summary>
    /// Filters the registered health checks executed for the liveness endpoint.
    /// </summary>
    /// <param name="predicate">Predicate selecting which checks belong to liveness</param>
    /// <returns>The builder instance</returns>
    public DependentHealthConcernBuilder Liveness(Func<HealthCheckRegistration, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);

        _livenessPredicate = predicate;

        return this;
    }

    /// <summary>
    /// Sets the single path segment for the liveness endpoint (defaults to <c>healthz</c>).
    /// </summary>
    /// <param name="path">The single path segment without slashes</param>
    /// <returns>The builder instance</returns>
    public DependentHealthConcernBuilder LivenessPath(string path)
    {
        _livenessPath = NormalizePath(path);

        return this;
    }

    /// <summary>
    /// Sets the single path segment for the readiness endpoint (defaults to <c>ready</c>).
    /// </summary>
    /// <param name="path">The single path segment without slashes</param>
    /// <returns>The builder instance</returns>
    public DependentHealthConcernBuilder ReadinessPath(string path)
    {
        _readinessPath = NormalizePath(path);

        return this;
    }

    public IConcern Build(IHandler content)
    {
        if (string.Equals(_livenessPath, _readinessPath, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Liveness and readiness paths must be different.");
        }

        HealthCheckService? service = null;

        var livenessPredicate = _livenessPredicate;
        var readinessPredicate = _readinessPredicate;

        Func<ValueTask<HealthCheckStatus>>? livenessCheck = livenessPredicate != null
            ? () => CheckAsync(service, livenessPredicate)
            : null;

        Func<ValueTask<HealthCheckStatus>> readinessCheck = () => CheckAsync(service, readinessPredicate);

        return new HealthConcern(
            content,
            _livenessPath,
            _readinessPath,
            livenessCheck,
            readinessCheck,
            server =>
            {
                var provider = server.GetServiceProvider();

                service = provider.GetService<HealthCheckService>()
                    ?? throw new InvalidOperationException("Unable to retrieve HealthCheckService from the service provider. Ensure services.AddHealthChecks() has been called.");
            });
    }

    private static async ValueTask<HealthCheckStatus> CheckAsync(HealthCheckService? service, Func<HealthCheckRegistration, bool>? predicate)
    {
        if (service == null)
        {
            throw new InvalidOperationException("HealthCheckService has not been initialized. Ensure PrepareAsync has been called.");
        }

        var report = await service.CheckHealthAsync(predicate);

        return report.Status switch
        {
            HealthStatus.Healthy => HealthCheckStatus.Healthy,
            HealthStatus.Degraded => HealthCheckStatus.Degraded,
            _ => HealthCheckStatus.Unhealthy
        };
    }

    private static string NormalizePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var normalized = path.StartsWith('/') ? path[1..] : path;

        if (normalized.Length == 0 || normalized.Contains('/'))
        {
            throw new ArgumentException("Health check path must be a single path segment without '/'.", nameof(path));
        }

        return normalized;
    }

    #endregion

}
