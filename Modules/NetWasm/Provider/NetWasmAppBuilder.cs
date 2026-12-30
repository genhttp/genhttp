using GenHTTP.Api.Content;

using GenHTTP.Modules.Compression.Algorithms;
using GenHTTP.Modules.SinglePageApplications;

using NetWasm.UI.ServerFunctions;

namespace GenHTTP.Modules.NetWasm.Provider;

public sealed class NetWasmAppBuilder(DirectoryInfo directory) : IHandlerBuilder<NetWasmAppBuilder>
{
    private readonly List<IConcernBuilder> _concerns = [];

    private ServerFunctionHost? _functions;

    #region Functionality

    /// <summary>
    /// Answers the calls of the frontend to its server functions, including
    /// streams, which can be used to push data to the browser.
    /// </summary>
    /// <param name="functions">The contracts and their implementation</param>
    /// <remarks>
    /// Users authenticated by GenHTTP are available to the functions by their
    /// name and roles.
    /// </remarks>
    public NetWasmAppBuilder Functions(ServerFunctionHost functions)
    {
        _functions = functions;
        return this;
    }

    public NetWasmAppBuilder Add(IConcernBuilder concern)
    {
        _concerns.Add(concern);
        return this;
    }

    public IHandler Build()
    {
        var client = SinglePageApplication.From(directory)
                                          .ServerSideRouting()
                                          .AllowPrecompressed(new BrotliAlgorithm(), new GzipAlgorithm())
                                          .Add(new RevalidationConcernBuilder())
                                          .Build();

        var handler = (_functions != null) ? new FunctionHandler(_functions, client) : client;

        return Concerns.Chain(_concerns, handler);
    }

    #endregion

}
