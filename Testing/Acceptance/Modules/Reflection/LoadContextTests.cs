using System.Net;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.Reflection;
using GenHTTP.Modules.Webservices;

namespace GenHTTP.Testing.Acceptance.Modules.Reflection;

[TestClass]
public sealed class LoadContextTests
{

    #region Supporting data structures

    public sealed class PluginItem
    {

        public string Name { get; set; } = string.Empty;

    }

    public sealed class PluginService
    {

        [ResourceMethod]
        public async Task<List<PluginItem>> GetItems()
        {
            await Task.Yield();

            return [new() { Name = "service" }];
        }

    }

    public static class Plugin
    {

        public static IHandlerBuilder Create(ExecutionMode mode)
        {
            var inline = Inline.Create()
                               .Post((PluginItem item) => item)
                               .ExecutionMode(mode);

            return Layout.Create()
                         .AddService<PluginService>("service", mode: mode)
                         .Add("inline", inline);
        }

    }

    private sealed class PluginHost : IHandler
    {
        private IServer? _server;

        private IHandler? _plugin;

        public ValueTask PrepareAsync(IServer server)
        {
            _server = server;
            return ValueTask.CompletedTask;
        }

        public ValueTask<IResponse?> HandleAsync(IRequest request) => _plugin?.HandleAsync(request) ?? default;

        public async ValueTask LoadAsync(IHandler plugin)
        {
            await plugin.PrepareAsync(_server!);
            _plugin = plugin;
        }

        public void Unload() => _plugin = null;

    }

    #endregion

    #region Tests

    [TestMethod]
    [MultiEngineFrameworkTest]
    public async Task TestPluginCanBeUsedAndUnloaded(ServerEngine engine, ExecutionMode mode)
    {
        var plugins = new PluginHost();

        await using var host = await TestHost.RunAsync(plugins, engine: engine);

        var context = await UsePluginAsync(host, plugins, mode);

        for (var i = 0; i < 20 && context.IsAlive; i++)
        {
            await Task.Delay(250);

            ExpireJsonAccessors();

            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.IsFalse(context.IsAlive);
    }

    #endregion

    #region Helpers

    private static async Task<WeakReference> UsePluginAsync(TestHost host, PluginHost plugins, ExecutionMode mode)
    {
        var context = new AssemblyLoadContext("Plugin", isCollectible: true);

        using var assembly = new MemoryStream(await File.ReadAllBytesAsync(typeof(Plugin).Assembly.Location));

        var plugin = context.LoadFromStream(assembly).GetType(typeof(Plugin).FullName!)!;

        var handler = (IHandlerBuilder)plugin.GetMethod(nameof(Plugin.Create))!.Invoke(null, [mode])!;

        await plugins.LoadAsync(handler.Build());

        using var service = await host.GetResponseAsync("/service/");

        await service.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("[{\"name\":\"service\"}]", await service.GetContentAsync());

        var request = host.GetRequest("/inline/", HttpMethod.Post);
        request.Content = new StringContent("name: inline", null, "application/yaml");
        request.Headers.Add("Accept", "application/yaml");

        using var inline = await host.GetResponseAsync(request);

        await inline.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("name: inline", (await inline.GetContentAsync()).Trim());

        plugins.Unload();
        context.Unload();

        return new WeakReference(context);
    }

    // System.Text.Json statically caches member accessors for a second and
    // only evicts them when the metadata of another type is generated
    private static void ExpireJsonAccessors()
        => JsonSerializer.Serialize(new PluginItem(), new JsonSerializerOptions { TypeInfoResolver = new DefaultJsonTypeInfoResolver() });

    #endregion

}
