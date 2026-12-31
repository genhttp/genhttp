using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Text.Json;

using GenHTTP.Api.Content;
using GenHTTP.Api.Content.Documentation;

using GenHTTP.Modules.ApiBrowsing;
using GenHTTP.Modules.Inspection;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.Mcp;
using GenHTTP.Modules.OpenApi;
using GenHTTP.Modules.Webservices;

namespace GenHTTP.Testing.NativeAot.Cases;

internal static class DescriptionCases
{

    internal static void Register(Suite suite)
    {
        suite.Add("OpenAPI", async engine =>
        {
            var app = DescribeBooks();

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/openapi.json", "Native AOT", HttpStatusCode.NotImplemented);
            await host.GetAsync("/books/1", "SPQR");
        });

        suite.Add("API browsers", async engine =>
        {
            var app = Layout.Create().AddSwaggerUi().AddRedoc().AddScalar();

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/swagger/", "<html");
            await host.GetAsync("/redoc/", "<html");
            await host.GetAsync("/scalar/", "<html");
        });

        suite.Add("Inspection", async engine =>
        {
            var app = Content.From(Resource.FromString("content")).AddInspector();

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/", "content");
            await host.GetAsync("/?inspect", "\"request\"");
        });

        suite.Add("MCP", async engine =>
        {
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = AppJsonContext.Default };

            var app = Tools.Create()
                           .Serialization(options)
                           .Add<LibraryTools>()
                           .Add("ping", "Answers", () => "pong");

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await CallAsync(host, """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""", "protocolVersion");
            await CallAsync(host, """{"jsonrpc":"2.0","id":2,"method":"tools/list"}""", "find_book");
            await CallAsync(host, """{"jsonrpc":"2.0","id":3,"method":"tools/call","params":{"name":"find_book","arguments":{"id":4}}}""", "SPQR");
            await CallAsync(host, """{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"ping","arguments":{}}}""", "pong");

            Check.Throws<InvalidOperationException>(() => Tools.Create().Add("ping", "Answers", () => "pong").Build());
        });
    }

    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "The case expects the specification to be unavailable")]
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The case expects the specification to be unavailable")]
    private static IHandlerBuilder DescribeBooks() => Layout.Create()
                                                            .AddService<ServiceCases.BookService>("books", serializers: App.Serializers())
                                                            .AddOpenApi();

    private static Task CallAsync(TestHost host, string message, string expected) => host.SendAsync("/", HttpMethod.Post, message, "application/json", expected, configure: r =>
    {
        r.Headers.Add("Accept", "application/json, text/event-stream");
        r.Headers.Add("MCP-Protocol-Version", "2025-06-18");
    });

    public sealed class LibraryTools
    {

        [Tool(ReadOnly = true)]
        [Summary("Finds a book")]
        public async Task<Book> FindBook([Range(1, 10)] int id, Genre genre = Genre.History)
        {
            await Task.Yield();

            return new(id, "SPQR", genre);
        }

    }

}
