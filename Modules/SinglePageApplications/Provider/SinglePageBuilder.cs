using GenHTTP.Api.Content;
using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Infrastructure;

using GenHTTP.Modules.Files;
using GenHTTP.Modules.IO;

namespace GenHTTP.Modules.SinglePageApplications.Provider;

public sealed class SinglePageBuilder : IHandlerBuilder<SinglePageBuilder>
{
    private readonly List<IConcernBuilder> _concerns = [];

    private readonly List<ICompressionAlgorithm> _algorithms = [];

    private bool _serverSideRouting;

    private bool _ignoreFiles = true;

    private IResourceTree? _tree;

    private DirectoryInfo? _directory;

    #region Functionality

    public SinglePageBuilder Add(IConcernBuilder concern)
    {
        _concerns.Add(concern);
        return this;
    }

    public SinglePageBuilder Tree(IResourceTree tree)
    {
        _tree = tree;
        _directory = null;
        return this;
    }

    public SinglePageBuilder Tree(IBuilder<IResourceTree> tree) => Tree(tree.Build());

    public SinglePageBuilder Directory(DirectoryInfo directory)
    {
        _directory = directory;
        _tree = null;
        return this;
    }

    /// <summary>
    /// If enabled, GET and HEAD requests will be answered with the SPA index for
    /// every unknown route, which enables path based routing.
    /// </summary>
    /// <remarks>
    /// Files that do not exist (such as /robots.txt or /assets/app.js) and
    /// missing resources below /.well-known/ are not considered to be routes, so
    /// they will not be answered with the index. If the last segment of your routes
    /// can contain a dot (such as /users/john.doe), use <see cref="ServerSideRouting(bool)" />
    /// to serve the index for them as well.
    /// </remarks>
    public SinglePageBuilder ServerSideRouting() => ServerSideRouting(true);

    /// <summary>
    /// Enables path based routing by serving the SPA index for unknown routes
    /// and specifies how requests for missing files are handled.
    /// </summary>
    /// <param name="ignoreFiles">
    /// true, if the index should not be served for missing files (the last segment of the path
    /// has a file extension) and missing resources below /.well-known/, false to serve
    /// the index for every path that does not exist
    /// </param>
    /// <example>
    /// <code>
    /// // serve the index for routes such as /users/john.doe
    /// var app = SinglePageApplication.From("./dist")
    ///                                .ServerSideRouting(ignoreFiles: false);
    /// </code>
    /// </example>
    public SinglePageBuilder ServerSideRouting(bool ignoreFiles)
    {
        _serverSideRouting = true;
        _ignoreFiles = ignoreFiles;
        return this;
    }

    /// <summary>
    /// Serves pre-compressed files that are placed next to the requested files by your
    /// frontend build. If you pass the brotli algorithm to this method, a request
    /// for "app.wasm" will be answered with "app.wasm.br", if this file exists and
    /// the client supports it.
    /// </summary>
    /// <param name="algorithms">The supported algorithms for pre-compression</param>
    /// <remarks>
    /// Applies to the files of the application, but not to the index served
    /// for the root and for unknown routes.
    /// </remarks>
    /// <example>
    /// <code>
    /// var app = SinglePageApplication.From("./dist")
    ///                                .AllowPrecompressed(new BrotliAlgorithm(), new GzipAlgorithm());
    /// </code>
    /// </example>
    public SinglePageBuilder AllowPrecompressed(params ICompressionAlgorithm[] algorithms)
    {
        _algorithms.AddRange(algorithms);
        return this;
    }

    public IHandler Build()
    {
        if (_directory != null)
        {
            var directoryTree = ResourceTree.FromDirectory(_directory).Build();

            var files = Assets.From(_directory).AllowPrecompressed([.._algorithms]).Build();

            return Concerns.Chain(_concerns, new SinglePageProvider(directoryTree, files, _serverSideRouting, _ignoreFiles));
        }

        var tree = _tree ?? throw new BuilderMissingPropertyException("tree");

        var resources = Assets.From(tree).AllowPrecompressed([.._algorithms]).Build();

        return Concerns.Chain(_concerns, new SinglePageProvider(tree, resources, _serverSideRouting, _ignoreFiles));
    }

    #endregion

}
