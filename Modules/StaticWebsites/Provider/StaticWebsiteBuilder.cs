using GenHTTP.Api.Content;
using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Infrastructure;

using GenHTTP.Modules.Files;
using GenHTTP.Modules.IO;

namespace GenHTTP.Modules.StaticWebsites.Provider;

public sealed class StaticWebsiteBuilder : IHandlerBuilder<StaticWebsiteBuilder>
{
    private readonly List<IConcernBuilder> _concerns = [];

    private IResourceTree? _tree;

    private DirectoryInfo? _directory;

    #region Functionality

    public StaticWebsiteBuilder Tree(IResourceTree tree)
    {
        _tree = tree;
        _directory = null;
        return this;
    }

    public StaticWebsiteBuilder Directory(DirectoryInfo directory)
    {
        _directory = directory;
        _tree = null;
        return this;
    }

    public StaticWebsiteBuilder Add(IConcernBuilder concern)
    {
        _concerns.Add(concern);
        return this;
    }

    public IHandler Build()
    {
        if (_directory != null)
        {
            var directoryTree = ResourceTree.FromDirectory(_directory).Build();

            return Concerns.Chain(_concerns, new StaticWebsiteHandler(directoryTree, Assets.From(_directory).Build()));
        }

        var tree = _tree ?? throw new BuilderMissingPropertyException("tree");

        return Concerns.Chain(_concerns,  new StaticWebsiteHandler( tree));
    }

    #endregion

}
