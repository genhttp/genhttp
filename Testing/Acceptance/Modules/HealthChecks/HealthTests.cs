using System.Net;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Functional;
using GenHTTP.Modules.HealthChecks;
using GenHTTP.Modules.Layouting;
using GenHTTP.Modules.OpenApi;
using GenHTTP.Testing.Acceptance.Modules.OpenApi;

using Microsoft.Extensions.Logging;

namespace GenHTTP.Testing.Acceptance.Modules.HealthChecks;

[TestClass]
public sealed class HealthTests
{

    private sealed class RecordingLoggerProvider : ILoggerProvider
    {

        public List<LogEntry> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new RecordingLogger(Entries);

        public void Dispose() { }

        private sealed class RecordingLogger(List<LogEntry> entries) : ILogger
        {

            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                entries.Add(new LogEntry(logLevel, exception));
            }

        }

    }

    private sealed record LogEntry(LogLevel Level, Exception? Exception);

    [TestMethod]
    [MultiEngineTest]
    public async Task TestZeroConfigEndpoints(ServerEngine engine)
    {
        await using var host = new TestHost(Layout.Create().Build(), serverEngine: engine);

        host.Host.AddHealth();

        await host.StartAsync();

        using var health = await host.GetResponseAsync("/healthz");

        await health.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Healthy", await health.GetContentAsync());
        Assert.AreEqual("no-store", health.GetHeader("Cache-Control"));

        using var ready = await host.GetResponseAsync("/ready");

        await ready.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Healthy", await ready.GetContentAsync());
        Assert.AreEqual("no-store", ready.GetHeader("Cache-Control"));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestHostReadinessTransitions(ServerEngine engine)
    {
        var isReady = false;

        await using var host = new TestHost(Layout.Create().Build(), serverEngine: engine);

        host.Host.AddHealth(() => isReady);

        await host.StartAsync();

        using var notReady = await host.GetResponseAsync("/ready");

        await notReady.AssertStatusAsync(HttpStatusCode.ServiceUnavailable);
        Assert.AreEqual("Unhealthy", await notReady.GetContentAsync());
        Assert.AreEqual("no-store", notReady.GetHeader("Cache-Control"));

        isReady = true;

        using var ready = await host.GetResponseAsync("/ready");

        await ready.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("Healthy", await ready.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestAsyncHostReadinessCheck(ServerEngine engine)
    {
        var isReady = false;

        await using var host = new TestHost(Layout.Create().Build(), serverEngine: engine);

        host.Host.AddHealth(async () =>
        {
            await Task.Yield();
            return isReady;
        });

        await host.StartAsync();

        using var notReady = await host.GetResponseAsync("/ready");
        await notReady.AssertStatusAsync(HttpStatusCode.ServiceUnavailable);

        isReady = true;

        using var ready = await host.GetResponseAsync("/ready");
        await ready.AssertStatusAsync(HttpStatusCode.OK);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestMultipleChecksAndCustomPaths(ServerEngine engine)
    {
        var cacheWarmed = true;
        var dbReachable = true;
        var alive = true;

        var health = Health.Create()
                           .Readiness(() => cacheWarmed)
                           .Readiness(async () =>
                           {
                               await Task.Yield();
                               return dbReachable;
                           })
                           .Liveness(() => alive)
                           .Liveness(async () =>
                           {
                               await Task.Yield();
                               return true;
                           })
                           .LivenessPath("/live")
                           .ReadinessPath("readiness");

        await using var host = new TestHost(Layout.Create().Build(), serverEngine: engine);

        host.Host.AddHealth(health);

        await host.StartAsync();

        using var defaultHealth = await host.GetResponseAsync("/healthz");
        await defaultHealth.AssertStatusAsync(HttpStatusCode.NotFound);

        using var liveOk = await host.GetResponseAsync("/live");
        await liveOk.AssertStatusAsync(HttpStatusCode.OK);

        using var readyOk = await host.GetResponseAsync("/readiness");
        await readyOk.AssertStatusAsync(HttpStatusCode.OK);

        dbReachable = false;

        using var readyFail = await host.GetResponseAsync("/readiness");
        await readyFail.AssertStatusAsync(HttpStatusCode.ServiceUnavailable);
        Assert.AreEqual("Unhealthy", await readyFail.GetContentAsync());

        alive = false;

        using var liveFail = await host.GetResponseAsync("/live");
        await liveFail.AssertStatusAsync(HttpStatusCode.ServiceUnavailable);
        Assert.AreEqual("Unhealthy", await liveFail.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestExceptionIsLoggedAndReturnsUnhealthy(ServerEngine engine)
    {
        using var provider = new RecordingLoggerProvider();
        using var factory = LoggerFactory.Create(b => b.AddProvider(provider));

        await using var host = new TestHost(Layout.Create().Build(), serverEngine: engine);

        Func<bool> failingCheck = () => throw new InvalidOperationException("secret-db-password");

        host.Host
            .Logging(factory, logRequests: false)
            .AddHealth(Health.ReadyWhen(failingCheck));

        await host.StartAsync();

        using var response = await host.GetResponseAsync("/ready");

        await response.AssertStatusAsync(HttpStatusCode.ServiceUnavailable);

        var body = await response.GetContentAsync();
        Assert.AreEqual("Unhealthy", body);
        Assert.IsFalse(body.Contains("secret-db-password", StringComparison.Ordinal));

        Assert.IsTrue(provider.Entries.Any(e => e.Level == LogLevel.Error && e.Exception is InvalidOperationException));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestHeadRequests(ServerEngine engine)
    {
        var app = Layout.Create()
                        .Add(Health.ReadyWhen(() => true));

        await using var host = await TestHost.RunAsync(app, engine: engine);

        using var healthRequest = host.GetRequest("/healthz", HttpMethod.Head);
        using var health = await host.GetResponseAsync(healthRequest);

        await health.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual(string.Empty, await health.GetContentAsync());
        Assert.AreEqual("no-store", health.GetHeader("Cache-Control"));

        using var readyRequest = host.GetRequest("/ready", HttpMethod.Head);
        using var ready = await host.GetResponseAsync(readyRequest);

        await ready.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual(string.Empty, await ready.GetContentAsync());
        Assert.AreEqual("no-store", ready.GetHeader("Cache-Control"));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestNonMatchingRequestsForwardToContent(ServerEngine engine)
    {
        var api = Inline.Create()
                        .Get("/items", () => "items")
                        .Post("/healthz", () => "posted")
                        .Get("/healthz/extra", () => "extra-health")
                        .Get("/ready/extra", () => "extra-ready")
                        .Add(Health.ReadyWhen(() => true));

        await using var host = await TestHost.RunAsync(api, engine: engine);

        using var items = await host.GetResponseAsync("/items");
        await items.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("items", await items.GetContentAsync());

        using var postHealthRequest = host.GetRequest("/healthz", HttpMethod.Post);
        using var postHealth = await host.GetResponseAsync(postHealthRequest);
        await postHealth.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("posted", await postHealth.GetContentAsync());

        using var extraHealth = await host.GetResponseAsync("/healthz/extra");
        await extraHealth.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("extra-health", await extraHealth.GetContentAsync());

        using var extraReady = await host.GetResponseAsync("/ready/extra");
        await extraReady.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("extra-ready", await extraReady.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestExcludedFromOpenApi(ServerEngine engine)
    {
        var app = Layout.Create()
                        .Add(Inline.Create().Get("/items", () => "ok"))
                        .Add(Health.ReadyWhen(() => true))
                        .Add(ApiDescription.Create());

        var doc = (await app.GetOpenApiAsync(engine)).Document!;

        Assert.IsTrue(doc.Paths.ContainsKey("/items"));
        Assert.IsFalse(doc.Paths.ContainsKey("/healthz"));
        Assert.IsFalse(doc.Paths.ContainsKey("/ready"));
    }

    [TestMethod]
    public void TestValidationErrors()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() => Health.ReadyWhen((Func<bool>)null!));
        Assert.ThrowsExactly<ArgumentNullException>(() => Health.ReadyWhen((Func<ValueTask<bool>>)null!));
        Assert.ThrowsExactly<ArgumentException>(() => Health.Create().LivenessPath(""));
        Assert.ThrowsExactly<ArgumentException>(() => Health.Create().ReadinessPath("/a/b"));
        Assert.ThrowsExactly<ArgumentException>(() => Health.Create().LivenessPath("/"));
        Assert.ThrowsExactly<InvalidOperationException>(() => Health.Create().LivenessPath("same").ReadinessPath("same").Build(Layout.Create().Build()));
    }

}
