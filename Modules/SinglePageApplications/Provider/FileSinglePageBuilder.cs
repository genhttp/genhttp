using GenHTTP.Api.Content;

using GenHTTP.Modules.Files;
using GenHTTP.Modules.Files.Multi;
using GenHTTP.Modules.IO;

namespace GenHTTP.Modules.SinglePageApplications.Provider;

/// <summary>
/// Configures a single page application that is served from a directory.
/// </summary>
public sealed class FileSinglePageBuilder : IHandlerBuilder<FileSinglePageBuilder>
{
    private readonly List<IConcernBuilder> _concerns = [];

    private readonly DirectoryInfo _directory;

    private bool _serverSideRouting;

    private TimeSpan? _refreshInterval;

    #region Initialization

    internal FileSinglePageBuilder(DirectoryInfo directory)
    {
        _directory = directory;
    }

    #endregion

    #region Functionality

    /// <summary>
    /// If enabled, the server will serve the SPA index for
    /// every unknown route, which enables path based routing.
    /// </summary>
    public FileSinglePageBuilder ServerSideRouting()
    {
        _serverSideRouting = true;
        return this;
    }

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
    /// The index file is read from the directory tree and is not affected by this setting.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown if the given interval is negative</exception>
    public FileSinglePageBuilder RefreshInterval(TimeSpan interval)
    {
        if (interval < TimeSpan.Zero && interval != Timeout.InfiniteTimeSpan)
        {
            throw new ArgumentOutOfRangeException(nameof(interval), interval, "The refresh interval must not be negative.");
        }

        _refreshInterval = interval;
        return this;
    }

    public FileSinglePageBuilder Add(IConcernBuilder concern)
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

        return Concerns.Chain(_concerns, new SinglePageProvider(tree, resources.Build(), _serverSideRouting));
    }

    #endregion

}
