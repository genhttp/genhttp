using System.Globalization;
using System.Net;

using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Functional;
using GenHTTP.Modules.I18n;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.LoadBalancing;
using GenHTTP.Modules.Redirects;
using GenHTTP.Modules.ReverseProxy;
using GenHTTP.Modules.Security;
using GenHTTP.Modules.VirtualHosting;

namespace GenHTTP.Testing.NativeAot.Cases;

internal static class RoutingCases
{

    internal static void Register(Suite suite)
    {
        suite.Add("Proxies and load balancing", async engine =>
        {
            var upstream = Inline.Create()
                                 .Get((IRequest request) => request.Header.Method.ToString())
                                 .Post((Stream body) => body);

            await using var upstreamHost = await TestHost.RunAsync(upstream, engine: engine);

            var app = Layout.Create()
                            .Add("proxy", Proxy.Create().Upstream(upstreamHost.GetUrl()))
                            .Add("balanced", LoadBalancer.Create().Proxy(upstreamHost.GetUrl()))
                            .Add("redirect", Redirect.To("https://genhttp.org/", true));

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/proxy/", "GET");
            await host.SendAsync("/proxy/", HttpMethod.Post, "echo", "text/plain", "echo");
            await host.GetAsync("/balanced/", "GET");
            await host.GetAsync("/redirect/", "", HttpStatusCode.TemporaryRedirect);
        });

        suite.Add("Virtual hosts and CORS", async engine =>
        {
            var app = VirtualHosts.Create()
                                  .Add("one.local", Content.From(Resource.FromString("one")))
                                  .Default(Content.From(Resource.FromString("default")))
                                  .Add(CorsPolicy.Permissive());

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/", "one", configure: r => r.Headers.Host = "one.local");
            await host.GetAsync("/", "default");
        });

        suite.Add("Localization", async engine =>
        {
            var localization = Localization.Create()
                                           .FromQuery()
                                           .FromHeader()
                                           .Setter(currentCulture: true)
                                           .Default(CultureInfo.GetCultureInfo("en"));

            var app = Inline.Create()
                            .Get(() => CultureInfo.CurrentCulture.Name)
                            .Add(localization);

            await using var host = await TestHost.RunAsync(app, engine: engine);

            await host.GetAsync("/?lang=fr", "fr");
            await host.GetAsync("/", "de", configure: r => r.Headers.AcceptLanguage.Add(new("de")));
        });
    }

}
