using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using Microsoft.Extensions.Logging;

using StringContent = GenHTTP.Modules.IO.Strings.StringContent;

namespace GenHTTP.Modules.HealthChecks.Concern;

/// <summary>
/// Serves liveness and readiness probe endpoints without exposing them in OpenAPI discovery.
/// </summary>
public sealed class HealthConcern : IConcern
{
    internal const string DefaultLivenessPath = "healthz";

    internal const string DefaultReadinessPath = "ready";

    private const string LivenessProbeName = "liveness";

    private const string ReadinessProbeName = "readiness";

    private const string HealthyBody = "Healthy";

    private const string DegradedBody = "Degraded";

    private const string UnhealthyBody = "Unhealthy";

    private static readonly ByteString CacheControlHeader = new("Cache-Control");

    private static readonly ByteString NoStoreValue = new("no-store");

    private readonly PathSegment _livenessPath;

    private readonly PathSegment _readinessPath;

    private readonly Func<ValueTask<HealthCheckStatus>>? _livenessCheck;

    private readonly Func<ValueTask<HealthCheckStatus>>? _readinessCheck;

    private readonly Action<IServer>? _onPrepare;

    #region Get-/Setters

    public IHandler Content { get; }

    #endregion

    #region Initialization

    /// <summary>
    /// Creates a new health concern instance serving the specified liveness and readiness paths.
    /// </summary>
    /// <param name="content">The wrapped handler</param>
    /// <param name="livenessPath">The single path segment for the liveness probe</param>
    /// <param name="readinessPath">The single path segment for the readiness probe</param>
    /// <param name="livenessCheck">Optional delegate evaluating liveness status; when <c>null</c>, returns <see cref="HealthCheckStatus.Healthy"/></param>
    /// <param name="readinessCheck">Optional delegate evaluating readiness status; when <c>null</c>, returns <see cref="HealthCheckStatus.Healthy"/></param>
    /// <param name="onPrepare">Optional callback invoked during <see cref="PrepareAsync"/> after the inner handler has been prepared</param>
    public HealthConcern(
        IHandler content,
        string livenessPath,
        string readinessPath,
        Func<ValueTask<HealthCheckStatus>>? livenessCheck,
        Func<ValueTask<HealthCheckStatus>>? readinessCheck,
        Action<IServer>? onPrepare = null)
    {
        Content = content;

        _livenessPath = new PathSegment(livenessPath);
        _readinessPath = new PathSegment(readinessPath);

        _livenessCheck = livenessCheck;
        _readinessCheck = readinessCheck;
        _onPrepare = onPrepare;
    }

    #endregion

    #region Functionality

    public async ValueTask PrepareAsync(IServer server)
    {
        await Content.PrepareAsync(server);

        _onPrepare?.Invoke(server);
    }

    public ValueTask<IResponse?> HandleAsync(IRequest request)
    {
        var method = request.Header.Method;

        if (method == RequestMethod.Get || method == RequestMethod.Head)
        {
            var target = request.Header.Target;

            if (target.IsLast)
            {
                var current = target.Current;

                if (current == _livenessPath)
                {
                    var livenessCheck = _livenessCheck;

                    return livenessCheck != null
                        ? EvaluateAsync(request, livenessCheck, LivenessProbeName)
                        : new ValueTask<IResponse?>(BuildResponse(request, ResponseStatus.Ok, HealthyBody));
                }

                if (current == _readinessPath)
                {
                    var readinessCheck = _readinessCheck;

                    return readinessCheck != null
                        ? EvaluateAsync(request, readinessCheck, ReadinessProbeName)
                        : new ValueTask<IResponse?>(BuildResponse(request, ResponseStatus.Ok, HealthyBody));
                }
            }
        }

        return Content.HandleAsync(request);
    }

    private static async ValueTask<IResponse?> EvaluateAsync(IRequest request, Func<ValueTask<HealthCheckStatus>> check, string probe)
    {
        try
        {
            var status = await check();

            return status switch
            {
                HealthCheckStatus.Healthy => BuildResponse(request, ResponseStatus.Ok, HealthyBody),
                HealthCheckStatus.Degraded => BuildResponse(request, ResponseStatus.Ok, DegradedBody),
                _ => BuildResponse(request, ResponseStatus.ServiceUnavailable, UnhealthyBody)
            };
        }
        catch (Exception ex)
        {
            request.Server.Logging.CreateLogger<HealthConcern>().CheckFailed(ex, probe);

            return BuildResponse(request, ResponseStatus.ServiceUnavailable, UnhealthyBody);
        }
    }

    private static IResponse BuildResponse(IRequest request, ResponseStatus status, string body) => request.Respond()
                                                                                                           .Status(status)
                                                                                                           .Header(CacheControlHeader, NoStoreValue)
                                                                                                           .Content(StringContent.Rent(body))
                                                                                                           .Build();

    #endregion

}
