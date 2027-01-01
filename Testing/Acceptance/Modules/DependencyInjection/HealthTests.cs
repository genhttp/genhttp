using System.Net;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.DependencyInjection;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.OpenApi;
using GenHTTP.Testing.Acceptance.Modules.OpenApi;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GenHTTP.Testing.Acceptance.Modules.DependencyInjection;

[TestClass]
public sealed class HealthTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestZeroConfigRunsAllChecksForReadiness(ServerEngine engine)
    {
        var status = HealthStatus.Healthy;

        var services = new ServiceCollection();

        services.AddLogging()
                .AddHealthChecks()
                .AddCheck("db", () => new HealthCheckResult(status));

        await using var host = new TestHost(Layout.Create().Build(), serverEngine: engine);

        host.Host
            .AddDependencyInjection(services.BuildServiceProvider())
            .AddDependentHealth();

        await host.StartAsync();

        using var live = await host.GetResponseAsync("/healthz");
        await live.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Healthy", await live.GetContentAsync());
        Assert.AreEqual("no-store", live.GetHeader("Cache-Control"));

        using var readyHealthy = await host.GetResponseAsync("/ready");
        await readyHealthy.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Healthy", await readyHealthy.GetContentAsync());

        status = HealthStatus.Degraded;

        using var readyDegraded = await host.GetResponseAsync("/ready");
        await readyDegraded.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Degraded", await readyDegraded.GetContentAsync());

        status = HealthStatus.Unhealthy;

        using var readyUnhealthy = await host.GetResponseAsync("/ready");
        await readyUnhealthy.AssertStatusAsync(HttpStatusCode.ServiceUnavailable);
        Assert.AreEqual("Unhealthy", await readyUnhealthy.GetContentAsync());

        using var liveStillOk = await host.GetResponseAsync("/healthz");
        await liveStillOk.AssertStatusAsync(HttpStatusCode.OK);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestTagFilteringAndCustomPaths(ServerEngine engine)
    {
        var readyStatus = HealthStatus.Healthy;
        var liveStatus = HealthStatus.Healthy;

        var services = new ServiceCollection();

        services.AddLogging()
                .AddHealthChecks()
                .AddCheck("readiness-check", () => new HealthCheckResult(readyStatus), tags: ["ready"])
                .AddCheck("liveness-check", () => new HealthCheckResult(liveStatus), tags: ["live"]);

        var health = DependentHealth.Create()
                                    .Readiness(r => r.Tags.Contains("ready"))
                                    .Liveness(r => r.Tags.Contains("live"))
                                    .LivenessPath("live")
                                    .ReadinessPath("readiness");

        await using var host = new TestHost(Layout.Create().Build(), serverEngine: engine);

        // Register before DI to ensure concern registration order does not matter
        host.Host
            .AddDependentHealth(health)
            .AddDependencyInjection(services.BuildServiceProvider());

        await host.StartAsync();

        readyStatus = HealthStatus.Unhealthy;

        using var ready = await host.GetResponseAsync("/readiness");
        await ready.AssertStatusAsync(HttpStatusCode.ServiceUnavailable);

        using var live = await host.GetResponseAsync("/live");
        await live.AssertStatusAsync(HttpStatusCode.OK);

        readyStatus = HealthStatus.Healthy;
        liveStatus = HealthStatus.Unhealthy;

        using var liveFail = await host.GetResponseAsync("/live");
        await liveFail.AssertStatusAsync(HttpStatusCode.ServiceUnavailable);

        using var readyOk = await host.GetResponseAsync("/readiness");
        await readyOk.AssertStatusAsync(HttpStatusCode.OK);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestExcludedFromOpenApi(ServerEngine engine)
    {
        var services = new ServiceCollection();

        services.AddLogging()
                .AddHealthChecks()
                .AddCheck("self", () => HealthCheckResult.Healthy());

        var app = Layout.Create()
                        .Add(Inline.Create().Get("/items", () => "ok"))
                        .Add(DependentHealth.Create())
                        .Add(ApiDescription.Create());

        await using var host = new TestHost(app.Build(), serverEngine: engine);

        host.Host.AddDependencyInjection(services.BuildServiceProvider());

        await host.StartAsync();

        using var response = await host.GetResponseAsync("/openapi.json");
        var doc = (await response.AsOpenApiAsync()).Document!;

        Assert.IsTrue(doc.Paths.ContainsKey("/items"));
        Assert.IsFalse(doc.Paths.ContainsKey("/healthz"));
        Assert.IsFalse(doc.Paths.ContainsKey("/ready"));
    }

    [TestMethod]
    public async Task TestMissingDependencyInjectionFailsFast()
    {
        await using var host = new TestHost(Layout.Create().Build());

        var concern = DependentHealth.Create().Build(Layout.Create().Build());

        await host.StartAsync();

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => concern.PrepareAsync(host.Host.Instance!).AsTask());
    }

    [TestMethod]
    public async Task TestMissingHealthCheckServiceFailsFast()
    {
        var services = new ServiceCollection();

        await using var host = new TestHost(Layout.Create().Build());

        host.Host.AddDependencyInjection(services.BuildServiceProvider());

        await host.StartAsync();

        var concern = DependentHealth.Create().Build(Layout.Create().Build());

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => concern.PrepareAsync(host.Host.Instance!).AsTask());
    }

    [TestMethod]
    public void TestValidationErrors()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => DependentHealth.Create().Readiness(null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => DependentHealth.Create().Liveness(null!));
        Assert.ThrowsExactly<ArgumentException>(() => DependentHealth.Create().LivenessPath("a/b"));
        Assert.ThrowsExactly<ArgumentException>(() => DependentHealth.Create().ReadinessPath(" "));
        Assert.ThrowsExactly<InvalidOperationException>(() => DependentHealth.Create().LivenessPath("same").ReadinessPath("same").Build(Layout.Create().Build()));
    }

}
