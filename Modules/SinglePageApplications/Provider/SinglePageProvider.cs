using GenHTTP.Api.Content;
using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Files;
using GenHTTP.Modules.IO;

namespace GenHTTP.Modules.SinglePageApplications.Provider;

public sealed class SinglePageProvider : IHandler
{
    private static readonly HashSet<PathSegment> IndexFiles =
    [
        new("index.html"),
        new("index.htm")
    ];

    private static readonly PathSegment WellKnown = new(".well-known");

    private IHandler? _index;

    #region Get-/Setters

    private IResourceTree Tree { get; }

    private IHandler Resources { get; }

    private bool ServerSideRouting { get; }

    private bool IgnoreFiles { get; }

    #endregion

    #region Initialization

    public SinglePageProvider(IResourceTree tree, bool serverSideRouting) : this(tree, Assets.From(tree).Build(), serverSideRouting, true)
    {

    }

    internal SinglePageProvider(IResourceTree tree, IHandler resources, bool serverSideRouting, bool ignoreFiles)
    {
        Tree = tree;
        Resources = resources;
        ServerSideRouting = serverSideRouting;
        IgnoreFiles = ignoreFiles;
    }

    #endregion

    #region Functionality

    public async ValueTask<IResponse?> HandleAsync(IRequest request)
    {
        var header = request.Header;
        
        var method = header.Method;

        if (method != RequestMethod.Get && method != RequestMethod.Head)
        {
            // early exit to avoid the body allocation issue
            return null;
        }
        
        var target = header.Target;
        
        if (target.Current == null)
        {
            var index = await GetIndex();

            if (index != null)
            {
                return await index.HandleAsync(request);
            }
        }
        else
        {
            target.DenyPathTraversal();

            // resolving a resource may advance the target
            var root = target.Current.Value;

            var result = await Resources.HandleAsync(request);
            
            if (result == null)
            {
                var index = await GetIndex();

                if (index != null && ServerSideRouting && IsRoute(request, root))
                {
                    return await index.HandleAsync(request);
                }
            }

            return result;
        }

        return null;
    }

    private bool IsRoute(IRequest request, PathSegment root)
        => !IgnoreFiles || (root != WellKnown && !IsFile(request.Header.Path.Bytes));

    private static bool IsFile(ReadOnlyMemory<byte> path)
    {
        var start = path.Span.LastIndexOf((byte)'/') + 1;

        var name = PercentEncoding.Decode(path[start..]).Span;

        var dot = name.LastIndexOf((byte)'.');

        return dot >= 0 && dot < name.Length - 1;
    }

    private async ValueTask<IHandler?> GetIndex()
    {
        if (_index == null)
        {
            foreach (var index in IndexFiles)
            {
                IResource? indexFile;

                if ((indexFile = await Tree.TryGetResourceAsync(index)) != null)
                {
                    _index = Content.From(indexFile)
                                    .Build();

                    break;
                }
            }
        }

        return _index;
    }

    public ValueTask PrepareAsync(IServer server) => Resources.PrepareAsync(server);

    #endregion

}
