using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace GenHTTP.Modules.IO.Embedded;

internal static class Extensions
{

    [UnconditionalSuppressMessage("SingleFile", "IL3000", Justification = "An empty location is handled")]
    internal static DateTime GetModificationDate(this Assembly assembly)
    {
        var location = assembly.Location;

        if (!string.IsNullOrEmpty(location))
        {
            var sourceFile = new FileInfo(location);

            return sourceFile.Exists ? sourceFile.LastWriteTimeUtc : DateTime.UtcNow;
        }

        return DateTime.UtcNow;
    }

}
