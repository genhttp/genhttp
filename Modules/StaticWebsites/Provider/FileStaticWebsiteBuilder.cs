using GenHTTP.Api.Content;

using GenHTTP.Modules.Files;
using GenHTTP.Modules.Files.Multi;
using GenHTTP.Modules.IO;

namespace GenHTTP.Modules.StaticWebsites.Provider;

/// <summary>
/// Configures a static website that is served from a directory.
/// </summary>
public sealed class FileStaticWebsiteBuilder : IHandlerBuilder<FileStaticWebsiteBuilder>
{
    private readonly List<IConcernBuilder> _concerns = [];

    private readonly DirectoryInfo _directory;

    private TimeSpan? _refreshInterval;

    #region Initialization

    internal FileStaticWebsiteBuilder(DirectoryInfo directory)
    {
        _directory = directory;
    }

    #endregion

    #region Functionality

    /// <summary>
    /// How often the directory may be re-scanned for changes, as described by
    /// <see cref="FileAssetsBuilder.RefreshInterval(TimeSpan)" />. Only affects the
    /// implementation on Ioxide, which serves the files from a snapshot of the directory.
    /// </summary>
    /// <param name="interval">
    /// The time between two scans, <see cref="TimeSpan.Zero" /> to scan on every request
    /// or <see cref="Timeout.InfiniteTimeSpan" /> to never re-scan the directory
    /// </param>
    /// <remarks>
    /// Index files are read from the directory tree and are not affected by this setting.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if the given interval is negative</exception>
    public FileStaticWebsiteBuilder RefreshInterval(TimeSpan interval)
    {
        if (interval < TimeSpan.Zero && interval != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), interval, "The refresh interval must not be negative.");
        }

        _refreshInterval = interval;
        return this;
    }

    public FileStaticWebsiteBuilder Add(IConcernBuilder concern)
    {
        _concerns.Add(concern);
        return this;
    }

    public IHandler Build()
    {
        var tree = ResourceTree.FromDirectory(_directory).Build();

        var resources = Assets.From(_directory);

        if (_refreshInterval != null)
        {
            resources.RefreshInterval(_refreshInterval.Value);
        }

        return Concerns.Chain(_concerns, new StaticWebsiteHandler(tree, resources.Build()));
    }

    #endregion

}
