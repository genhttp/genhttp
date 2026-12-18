using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.SinglePageApplications.Provider;

namespace GenHTTP.Modules.SinglePageApplications;

public static class SinglePageApplication
{

    public static SinglePageBuilder From(IBuilder<IResourceTree> tree) => From(tree.Build());

    public static SinglePageBuilder From(IResourceTree tree) => new SinglePageBuilder().Tree(tree);

    /// <summary>
    /// Creates a single page application that is served from the given directory,
    /// such as the output folder of your frontend build.
    /// </summary>
    /// <param name="directory">The directory containing the index file and the assets of the application</param>
    /// <returns>The newly created builder to configure the application</returns>
    /// <remarks>
    /// Compared to the generic tree based version, the files of the application are served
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
    public static FileSinglePageBuilder From(string directory) => From(new DirectoryInfo(directory));

    /// <summary>
    /// Creates a single page application that is served from the given directory,
    /// such as the output folder of your frontend build.
    /// </summary>
    /// <param name="directory">The directory containing the index file and the assets of the application</param>
    /// <returns>The newly created builder to configure the application</returns>
    /// <remarks>
    /// Compared to the generic tree based version, the files of the application are served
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
    public static FileSinglePageBuilder From(DirectoryInfo directory) => new(directory);

}
