using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.SinglePageApplications.Provider;

namespace GenHTTP.Modules.SinglePageApplications;

/// <summary>
/// Serves a single page application (such as an Angular, React or Vue app)
/// by answering requests to the root with its index file (index.html or index.htm)
/// and all other requests with the files of the application.
/// </summary>
public static class SinglePageApplication
{

    /// <summary>
    /// Creates a single page application that is served from the given resource tree,
    /// e.g. the output of your frontend build embedded into your assembly.
    /// </summary>
    /// <param name="tree">The builder of the tree containing the index file and the assets of the application</param>
    /// <returns>The newly created builder to configure the application</returns>
    /// <remarks>
    /// To serve the application from a directory, use <see cref="From(string)" /> instead,
    /// which uses a handler optimized for directories.
    /// </remarks>
    /// <example>
    /// <code>
    /// var app = SinglePageApplication.From(ResourceTree.FromAssembly("App"))
    ///                                .ServerSideRouting();
    /// </code>
    /// </example>
    public static SinglePageBuilder From(IBuilder<IResourceTree> tree) => From(tree.Build());

    /// <summary>
    /// Creates a single page application that is served from the given resource tree,
    /// e.g. the output of your frontend build embedded into your assembly.
    /// </summary>
    /// <param name="tree">The tree containing the index file and the assets of the application</param>
    /// <returns>The newly created builder to configure the application</returns>
    /// <remarks>
    /// To serve the application from a directory, use <see cref="From(DirectoryInfo)" /> instead,
    /// which uses a handler optimized for directories.
    /// </remarks>
    /// <example>
    /// <code>
    /// var tree = ResourceTree.FromAssembly("App").Build();
    ///
    /// var app = SinglePageApplication.From(tree)
    ///                                .ServerSideRouting();
    /// </code>
    /// </example>
    public static SinglePageBuilder From(IResourceTree tree) => new SinglePageBuilder().Tree(tree);

    /// <summary>
    /// Creates a single page application that is served from the given directory,
    /// such as the output folder of your frontend build.
    /// </summary>
    /// <param name="directory">The directory containing the index file and the assets of the application</param>
    /// <returns>The newly created builder to configure the application</returns>
    /// <remarks>
    /// Compared to the tree based version, the files of the application are served
    /// by a handler that is optimized for directories (using the native file serving of the
    /// Ioxide engine, if available). The index file (index.html or index.htm) is still read
    /// from the directory tree. The directory needs to exist when the handler is built.
    /// </remarks>
    /// <example>
    /// <code>
    /// var app = SinglePageApplication.From("./dist")
    ///                                .ServerSideRouting();
    /// </code>
    /// </example>
    public static SinglePageBuilder From(string directory) => From(new DirectoryInfo(directory));

    /// <summary>
    /// Creates a single page application that is served from the given directory,
    /// such as the output folder of your frontend build.
    /// </summary>
    /// <param name="directory">The directory containing the index file and the assets of the application</param>
    /// <returns>The newly created builder to configure the application</returns>
    /// <remarks>
    /// Compared to the tree based version, the files of the application are served
    /// by a handler that is optimized for directories (using the native file serving of the
    /// Ioxide engine, if available). The index file (index.html or index.htm) is still read
    /// from the directory tree. The directory needs to exist when the handler is built.
    /// </remarks>
    /// <example>
    /// <code>
    /// var app = SinglePageApplication.From(new DirectoryInfo("./dist"))
    ///                                .ServerSideRouting();
    /// </code>
    /// </example>
    public static SinglePageBuilder From(DirectoryInfo directory) => new SinglePageBuilder().Directory(directory);

}
