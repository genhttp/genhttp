using System.Net.WebSockets;
using System.Text;

using GenHTTP.Api.Content;
using GenHTTP.Api.Content.Documentation;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Controllers;
using GenHTTP.Modules.DependencyInjection;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.Mcp;
using GenHTTP.Modules.Reflection;
using GenHTTP.Modules.Webservices;
using GenHTTP.Modules.Websockets;

using Microsoft.Extensions.DependencyInjection;

namespace GenHTTP.Testing.NativeAot.Cases;

internal static class DependencyInjectionCases
{

    internal static void Register(Suite suite)
    {
        suite.Add("Dependency injection", async engine =>
        {
            var app = Layout.Create()
                            .AddDependentService<GreetingService>("service")
                            .AddDependentController<GreetingController>("controller")
                            .Add("inline", DependentInline.Create().Get((Greeter greeter) => greeter.Greet("inline")))
                            .Add("handler", Dependent.Handler<GreetingHandler>())
                            .Add("tools", DependentTools.Create().Serialization(App.JsonOptions()).Add<GreetingTools>())
                            .Add("imperative", Websocket.Imperative().DependentHandler<ImperativeGreeter>())
                            .Add("reactive", Websocket.Reactive().DependentHandler<ReactiveGreeter>())
                            .Add(Dependent.Concern<GreetingConcern>());

            await using var host = new TestHost(app.Build(), serverEngine: engine);

            var services = new ServiceCollection().AddSingleton<Greeter>();

            host.Host.AddDependencyInjection(services.BuildServiceProvider());

            await host.StartAsync();

            await host.GetAsync("/service/", "Hello service");
            await host.GetAsync("/controller/", "Hello controller");
            await host.GetAsync("/inline/", "Hello inline");
            await host.GetAsync("/handler/", "Hello handler");

            await host.SendAsync("/tools/", HttpMethod.Post, """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"greet","arguments":{}}}""", "application/json", "Hello tools", configure: r =>
            {
                r.Headers.Add("Accept", "application/json, text/event-stream");
                r.Headers.Add("MCP-Protocol-Version", "2025-06-18");
            });

            Check.Equal("Hello imperative", await ReceiveAsync(host, "/imperative/"));
            Check.Equal("Hello reactive", await ReceiveAsync(host, "/reactive/"));
        });
    }

    private static async Task<string> ReceiveAsync(TestHost host, string path)
    {
        using var client = new ClientWebSocket();

        await client.ConnectAsync(new Uri($"ws://localhost:{host.Port}{path}"), CancellationToken.None);

        var buffer = new byte[1024];

        var result = await client.ReceiveAsync(buffer, CancellationToken.None);

        return Encoding.UTF8.GetString(buffer, 0, result.Count);
    }

    public sealed class Greeter
    {

        public string Greet(string name) => $"Hello {name}";

    }

    public sealed class GreetingService(Greeter greeter)
    {

        [ResourceMethod]
        public string Get() => greeter.Greet("service");

    }

    public sealed class GreetingController(Greeter greeter)
    {

        [ControllerAction(Method.Get)]
        public string Index() => greeter.Greet("controller");

    }

    public sealed class GreetingHandler(Greeter greeter) : IDependentHandler
    {

        public ValueTask<IResponse?> HandleAsync(IRequest request) => new(request.Respond().Content(greeter.Greet("handler")).Build());

    }

    public sealed class GreetingTools(Greeter greeter)
    {

        [Tool]
        [Summary("Greets the agent")]
        public string Greet() => greeter.Greet("tools");

    }

    public sealed class ImperativeGreeter(Greeter greeter) : IImperativeHandler
    {

        public async ValueTask HandleAsync(IImperativeConnection connection) => await connection.WritePayloadAsync(greeter.Greet("imperative"));

    }

    public sealed class ReactiveGreeter(Greeter greeter) : IReactiveHandler
    {

        public async ValueTask OnConnected(IReactiveConnection connection) => await connection.WritePayloadAsync(greeter.Greet("reactive"));

    }

    public sealed class GreetingConcern(Greeter greeter) : IDependentConcern
    {

        public async ValueTask<IResponse?> HandleAsync(IHandler content, IRequest request)
        {
            ArgumentNullException.ThrowIfNull(greeter);

            return await content.HandleAsync(request);
        }

    }

}
