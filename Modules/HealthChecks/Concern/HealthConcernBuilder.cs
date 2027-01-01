using GenHTTP.Api.Content;

namespace GenHTTP.Modules.HealthChecks.Concern;

/// <summary>
/// Builds a <see cref="HealthConcern"/> that serves liveness and readiness probe endpoints.
/// </summary>
public sealed class HealthConcernBuilder : IConcernBuilder
{
    private readonly List<Func<ValueTask<bool>>> _readinessChecks = [];

    private readonly List<Func<ValueTask<bool>>> _livenessChecks = [];

    private string _livenessPath = HealthConcern.DefaultLivenessPath;

    private string _readinessPath = HealthConcern.DefaultReadinessPath;

    #region Functionality

    /// <summary>
    /// Adds a synchronous readiness check. All registered readiness checks must return <c>true</c>.
    /// </summary>
    /// <param name="check">Returns <c>true</c> when the application is ready to accept traffic</param>
    /// <returns>The builder instance</returns>
    public HealthConcernBuilder Readiness(Func<bool> check)
    {
        ArgumentNullException.ThrowIfNull(check);

        _readinessChecks.Add(() => new ValueTask<bool>(check()));

        return this;
    }

    /// <summary>
    /// Adds an asynchronous readiness check. All registered readiness checks must return <c>true</c>.
    /// </summary>
    /// <param name="check">Returns <c>true</c> when the application is ready to accept traffic</param>
    /// <returns>The builder instance</returns>
    public HealthConcernBuilder Readiness(Func<ValueTask<bool>> check)
    {
        ArgumentNullException.ThrowIfNull(check);

        _readinessChecks.Add(check);

        return this;
    }

    /// <summary>
    /// Adds a synchronous liveness check. All registered liveness checks must return <c>true</c>.
    /// </summary>
    /// <param name="check">Returns <c>true</c> when the application is alive</param>
    /// <returns>The builder instance</returns>
    public HealthConcernBuilder Liveness(Func<bool> check)
    {
        ArgumentNullException.ThrowIfNull(check);

        _livenessChecks.Add(() => new ValueTask<bool>(check()));

        return this;
    }

    /// <summary>
    /// Adds an asynchronous liveness check. All registered liveness checks must return <c>true</c>.
    /// </summary>
    /// <param name="check">Returns <c>true</c> when the application is alive</param>
    /// <returns>The builder instance</returns>
    public HealthConcernBuilder Liveness(Func<ValueTask<bool>> check)
    {
        ArgumentNullException.ThrowIfNull(check);

        _livenessChecks.Add(check);

        return this;
    }

    /// <summary>
    /// Sets the single path segment for the liveness endpoint (defaults to <c>healthz</c>).
    /// </summary>
    /// <param name="path">The single path segment without slashes</param>
    /// <returns>The builder instance</returns>
    public HealthConcernBuilder LivenessPath(string path)
    {
        _livenessPath = NormalizePath(path);

        return this;
    }

    /// <summary>
    /// Sets the single path segment for the readiness endpoint (defaults to <c>ready</c>).
    /// </summary>
    /// <param name="path">The single path segment without slashes</param>
    /// <returns>The builder instance</returns>
    public HealthConcernBuilder ReadinessPath(string path)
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

        var liveness = _livenessChecks.Count > 0 ? CreateEvaluator(_livenessChecks.ToArray()) : null;
        var readiness = _readinessChecks.Count > 0 ? CreateEvaluator(_readinessChecks.ToArray()) : null;

        return new HealthConcern(content, _livenessPath, _readinessPath, liveness, readiness);
    }

    private static Func<ValueTask<HealthCheckStatus>> CreateEvaluator(Func<ValueTask<bool>>[] checks) => () => EvaluateChecksAsync(checks);

    private static async ValueTask<HealthCheckStatus> EvaluateChecksAsync(Func<ValueTask<bool>>[] checks)
    {
        foreach (var check in checks)
        {
            if (!await check())
            {
                return HealthCheckStatus.Unhealthy;
            }
        }

        return HealthCheckStatus.Healthy;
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
