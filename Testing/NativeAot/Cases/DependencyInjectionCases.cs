using GenHTTP.Api.Content;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Controllers;
using GenHTTP.Modules.DependencyInjection;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.Reflection;
using GenHTTP.Modules.Webservices;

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
                            .Add(Dependent.Concern<GreetingConcern>());

            await using var host = new TestHost(app.Build(), serverEngine: engine);

            var services = new ServiceCollection().AddSingleton<Greeter>();

            host.Host.AddDependencyInjection(services.BuildServiceProvider());

            await host.StartAsync();

            await host.GetAsync("/service/", "Hello service");
            await host.GetAsync("/controller/", "Hello controller");
            await host.GetAsync("/inline/", "Hello inline");
            await host.GetAsync("/handler/", "Hello handler");
        });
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

    public sealed class GreetingConcern(Greeter greeter) : IDependentConcern
    {

        public async ValueTask<IResponse?> HandleAsync(IHandler content, IRequest request)
        {
            ArgumentNullException.ThrowIfNull(greeter);

            return await content.HandleAsync(request);
        }

    }

}
