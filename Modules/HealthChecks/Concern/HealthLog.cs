using Microsoft.Extensions.Logging;

namespace GenHTTP.Modules.HealthChecks.Concern;

internal static partial class HealthLog
{

    [LoggerMessage(Level = LogLevel.Error, Message = "Health check probe '{Probe}' failed with an exception")]
    internal static partial void CheckFailed(this ILogger logger, Exception exception, string probe);

}
