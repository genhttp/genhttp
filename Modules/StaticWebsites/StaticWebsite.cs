using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.StaticWebsites.Provider;

namespace GenHTTP.Modules.StaticWebsites;

public static class StaticWebsite
{

    /// <summary>
    /// Creates a static website from the given resource tree which
    /// will automatically serve index files (index.html, index.htm)
    /// and provide a sitemap and robots instruction file.
    /// </summary>
    /// <param name="tree">The resource to generate the application from</param>
    public static StaticWebsiteBuilder From(IBuilder<IResourceTree> tree) => From(tree.Build());

    /// <summary>
    /// Creates a static website from the given resource tree which
    /// will automatically serve index files (index.html, index.htm)
    /// and provide a sitemap and robots instruction file.
    /// </summary>
    /// <param name="tree">The resource to generate the application from</param>
    public static StaticWebsiteBuilder From(IResourceTree tree) => new StaticWebsiteBuilder().Tree(tree);

    /// <summary>
    /// Creates a static website that is served from the given directory, such as
    /// the output folder of a static site generator. Requests to a directory
    /// will automatically be answered with its index file (index.html, index.htm).
    /// </summary>
    /// <param name="directory">The directory containing the website</param>
    /// <returns>The newly created builder to configure the website</returns>
    /// <remarks>
    /// Compared to the tree based version, the files of the website are served
    /// by a handler that is optimized for directories (using the native file serving of the
    /// Ioxide engine, if available). Index files are still read from the directory tree.
    /// The directory needs to exist when the handler is built.
    /// </remarks>
    /// <example>
    /// <code>
    /// var website = StaticWebsite.From("./public");
    /// </code>
    /// </example>
    public static StaticWebsiteBuilder From(string directory) => From(new DirectoryInfo(directory));

    /// <summary>
    /// Creates a static website that is served from the given directory, such as
    /// the output folder of a static site generator. Requests to a directory
    /// will automatically be answered with its index file (index.html, index.htm).
    /// </summary>
    /// <param name="directory">The directory containing the website</param>
    /// <returns>The newly created builder to configure the website</returns>
    /// <remarks>
    /// Compared to the tree based version, the files of the website are served
    /// by a handler that is optimized for directories (using the native file serving of the
    /// Ioxide engine, if available). Index files are still read from the directory tree.
    /// The directory needs to exist when the handler is built.
    /// </remarks>
    /// <example>
    /// <code>
    /// var website = StaticWebsite.From(new DirectoryInfo("./public"));
    /// </code>
    /// </example>
    public static StaticWebsiteBuilder From(DirectoryInfo directory) => new StaticWebsiteBuilder().Directory(directory);

}
