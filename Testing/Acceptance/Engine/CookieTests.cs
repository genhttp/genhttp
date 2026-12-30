using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Testing.Acceptance.Utilities;

namespace GenHTTP.Testing.Acceptance.Engine;

[TestClass]
public sealed class CookieTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCookieCanBeRead(ServerEngine engine)
    {
        string? cookie = null;

        var handler = new FunctionalHandler(responseProvider: r =>
        {
            cookie = r.Header.Headers.GetCookie("session");

            return r.Respond().Build();
        });

        await using var runner = await TestHost.RunAsync(handler.Wrap(), engine: engine);

        var request = runner.GetRequest();
        request.Headers.Add("Cookie", "first=1; session=abc123; third=3");

        using var _ = await runner.GetResponseAsync(request);

        Assert.AreEqual("abc123", cookie);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestMissingCookieReturnsNull(ServerEngine engine)
    {
        string? cookie = "not-null";

        var handler = new FunctionalHandler(responseProvider: r =>
        {
            cookie = r.Header.Headers.GetCookie("missing");

            return r.Respond().Build();
        });

        await using var runner = await TestHost.RunAsync(handler.Wrap(), engine: engine);

        var request = runner.GetRequest();
        request.Headers.Add("Cookie", "first=1; second=2");

        using var _ = await runner.GetResponseAsync(request);

        Assert.IsNull(cookie);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCookiesCanBeIterated(ServerEngine engine)
    {
        List<(string, string)>? cookies = null;

        var handler = new FunctionalHandler(responseProvider: r =>
        {
            var list = r.Header.Headers.GetCookies();

            cookies = [];

            for (var i = 0; i < list.Count; i++)
            {
                var entry = list.GetStringEntry(i);

                cookies.Add((entry.Key.ToString(), entry.Value.ToString()));
            }

            return r.Respond().Build();
        });

        await using var runner = await TestHost.RunAsync(handler.Wrap(), engine: engine);

        var request = runner.GetRequest();
        request.Headers.Add("Cookie", "first=1; second=2");

        using var _ = await runner.GetResponseAsync(request);

        CollectionAssert.AreEqual(new[] { ("first", "1"), ("second", "2") }, cookies);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestTrailingSeparatorIsIgnored(ServerEngine engine)
    {
        var count = 0;

        var handler = new FunctionalHandler(r =>
        {
            count = r.Header.Headers.GetCookies().Count;
            return r.Respond().Build();
        });

        await using var runner = await TestHost.RunAsync(handler, engine: engine);

        var request = runner.GetRequest();
        request.Headers.Add("Cookie", "first=1;  second=2; ;");

        using var _ = await runner.GetResponseAsync(request);

        Assert.AreEqual(2, count);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCookiesCanBeLookedUpByName(ServerEngine engine)
    {
        string? cookie = null;

        var handler = new FunctionalHandler(responseProvider: r =>
        {
            cookie = r.Header.Headers.GetCookies().GetEntry("second");

            return r.Respond().Build();
        });

        await using var runner = await TestHost.RunAsync(handler.Wrap(), engine: engine);

        var request = runner.GetRequest();
        request.Headers.Add("Cookie", "first=1; second=2");

        using var _ = await runner.GetResponseAsync(request);

        Assert.AreEqual("2", cookie);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCookieCanBeWritten(ServerEngine engine)
    {
        var handler = new FunctionalHandler(responseProvider: r => r.Respond().Cookie("session", "abc123").Build());

        await using var runner = await TestHost.RunAsync(handler.Wrap(), engine: engine);

        using var response = await runner.GetResponseAsync();

        response.Headers.TryGetValues("Set-Cookie", out var values);

        CollectionAssert.AreEqual(new[] { "session=abc123" }, values?.ToList());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCookieWithOptionsCanBeWritten(ServerEngine engine)
    {
        var expires = new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);

        var options = new CookieOptions
        {
            Expires = expires,
            MaxAge = TimeSpan.FromSeconds(86400),
            Domain = new ByteString("example.com"),
            Path = new ByteString("/api"),
            Secure = true,
            HttpOnly = true,
            SameSite = SameSite.Strict
        };

        var handler = new FunctionalHandler(responseProvider: r => r.Respond().Cookie("session", "abc123", options).Build());

        await using var runner = await TestHost.RunAsync(handler.Wrap(), engine: engine);

        using var response = await runner.GetResponseAsync();

        response.Headers.TryGetValues("Set-Cookie", out var values);

        var expected = $"session=abc123; Expires={expires.UtcDateTime:r}; Max-Age=86400; Domain=example.com; Path=/api; Secure; HttpOnly; SameSite=Strict";

        CollectionAssert.AreEqual(new[] { expected }, values?.ToList());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCookieWithExpiresOnlyCanBeWritten(ServerEngine engine)
    {
        var expires = new DateTimeOffset(2030, 1, 2, 3, 4, 5, TimeSpan.Zero);

        var options = new CookieOptions { Expires = expires };

        var handler = new FunctionalHandler(responseProvider: r => r.Respond().Cookie("session", "abc123", options).Build());

        await using var runner = await TestHost.RunAsync(handler.Wrap(), engine: engine);

        using var response = await runner.GetResponseAsync();

        response.Headers.TryGetValues("Set-Cookie", out var values);

        var expected = $"session=abc123; Expires={expires.UtcDateTime:r}";

        CollectionAssert.AreEqual(new[] { expected }, values?.ToList());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCookieCanBeDeleted(ServerEngine engine)
    {
        var options = new CookieOptions
        {
            MaxAge = TimeSpan.FromSeconds(-1),
            SameSite = SameSite.Lax
        };

        await AssertCookieAsync(engine, options, "session=; Max-Age=-1; SameSite=Lax", string.Empty);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestCrossSiteCookieCanBeWritten(ServerEngine engine)
    {
        var options = new CookieOptions
        {
            Secure = true,
            SameSite = SameSite.None
        };

        await AssertCookieAsync(engine, options, "session=abc123; Secure; SameSite=None", "abc123");
    }

    private static async Task AssertCookieAsync(ServerEngine engine, CookieOptions options, string expected, string value)
    {
        var handler = new FunctionalHandler(r => r.Respond().Cookie("session", value, options).Build());

        await using var runner = await TestHost.RunAsync(handler, engine: engine);

        using var response = await runner.GetResponseAsync();

        Assert.AreEqual(expected, response.GetHeader("Set-Cookie"));
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestMultipleCookiesCanBeWritten(ServerEngine engine)
    {
        var handler = new FunctionalHandler(responseProvider: r => r.Respond().Cookie("first", "1").Cookie("second", "2").Build());

        await using var runner = await TestHost.RunAsync(handler.Wrap(), engine: engine);

        using var response = await runner.GetResponseAsync();

        response.Headers.TryGetValues("Set-Cookie", out var values);

        CollectionAssert.AreEqual(new[] { "first=1", "second=2" }, values?.ToList());
    }

}
