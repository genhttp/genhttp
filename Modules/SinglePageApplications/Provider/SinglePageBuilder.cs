using GenHTTP.Api.Content;
using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Infrastructure;

using GenHTTP.Modules.Files;
using GenHTTP.Modules.IO;

namespace GenHTTP.Modules.SinglePageApplications.Provider;

public sealed class SinglePageBuilder : IHandlerBuilder<SinglePageBuilder>
{
    private readonly List<IConcernBuilder> _concerns = [];

    private bool _serverSideRouting;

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
    public SinglePageBuilder ServerSideRouting()
    {
        _serverSideRouting = true;
        return this;
    }

    public IHandler Build()
    {
        if (_directory != null)
        {
            var directoryTree = ResourceTree.FromDirectory(_directory).Build();

            return Concerns.Chain(_concerns, new SinglePageProvider(directoryTree, Assets.From(_directory).Build(), _serverSideRouting));
        }

        var tree = _tree ?? throw new BuilderMissingPropertyException("tree");

        return Concerns.Chain(_concerns,  new SinglePageProvider( tree, _serverSideRouting));
    }

    #endregion

}
