using GenHTTP.Modules.Compression.Algorithms;
using GenHTTP.Modules.NetWasm.Provider;
using GenHTTP.Modules.SinglePageApplications;
using GenHTTP.Modules.SinglePageApplications.Provider;

namespace GenHTTP.Modules.NetWasm;

/// <summary>
/// Serves a C# frontend that has been compiled to WebAssembly with NetWasm,
/// such as a NetWasm.UI app.
/// </summary>
public static class NetWasmClient
{

    /// <summary>
    /// Serves the frontend specified by the NetWasmClientProject property in the
    /// project file of your server, which is built along with it.
    /// </summary>
    /// <returns>The newly created builder to configure the application</returns>
    /// <remarks>
    /// Unknown routes are answered with the index of the app, so the client can
    /// handle them. Browsers revalidate files before using them from their cache, as
    /// the files of the app keep their name between builds.
    /// </remarks>
    /// <example>
    /// <code>
    /// var app = Layout.Create()
    ///                 .Add("api", api)
    ///                 .Add(NetWasmClient.Create());
    /// </code>
    /// </example>
    public static SinglePageBuilder Create()
    {
        var directory = new DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "client"));

        if (!directory.Exists)
        {
            throw new InvalidOperationException($"There is no frontend in '{directory.FullName}'. Set the NetWasmClientProject property in your project file to the .csproj of your frontend.");
        }

        return From(directory);
    }

    /// <summary>
    /// Serves a frontend that has already been published to the given directory.
    /// </summary>
    /// <param name="directory">The directory containing the published frontend</param>
    /// <returns>The newly created builder to configure the application</returns>
    public static SinglePageBuilder From(DirectoryInfo directory)
        => SinglePageApplication.From(directory)
                                .ServerSideRouting()
                                .AllowPrecompressed(new BrotliAlgorithm(), new GzipAlgorithm())
                                .Add(new RevalidationConcernBuilder());

}
