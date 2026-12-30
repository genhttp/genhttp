using GenHTTP.Modules.NetWasm.Provider;

namespace GenHTTP.Modules.NetWasm;

/// <summary>
/// Hosts a C# frontend that has been compiled to WebAssembly with NetWasm,
/// such as a NetWasm.UI app, along with the server functions it calls.
/// </summary>
public static class NetWasmApp
{

    /// <summary>
    /// Hosts the frontend specified by the NetWasmClientProject property in the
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
    /// var functions = new ServerFunctionHost()
    ///     .Add&lt;IChatApi, ChatService&gt;(o =&gt; o.AllowAnonymous());
    ///
    /// var app = NetWasmApp.Create()
    ///                     .Functions(functions);
    /// </code>
    /// </example>
    public static NetWasmAppBuilder Create()
    {
        var directory = new DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "client"));

        if (!directory.Exists)
        {
            throw new InvalidOperationException($"There is no frontend in '{directory.FullName}'. Set the NetWasmClientProject property in your project file to the .csproj of your frontend.");
        }

        return From(directory);
    }

    /// <summary>
    /// Hosts a frontend that has already been published to the given directory.
    /// </summary>
    /// <param name="directory">The directory containing the published frontend</param>
    /// <returns>The newly created builder to configure the application</returns>
    public static NetWasmAppBuilder From(DirectoryInfo directory) => new(directory);

}
