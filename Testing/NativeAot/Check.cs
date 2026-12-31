using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace GenHTTP.Testing.NativeAot;

internal static class Check
{

    internal static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Expected '{expected}' but got '{actual}'");
        }
    }

    internal static void Contains(string expected, string actual)
    {
        if (!actual.Contains(expected))
        {
            throw new InvalidOperationException($"Expected '{expected}' within '{actual}'");
        }
    }

    internal static void Throws<T>(Action action) where T : Exception
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Equal(typeof(T), e.GetType());
            return;
        }

        throw new InvalidOperationException($"Expected {typeof(T)} to be thrown");
    }

    internal static async Task GetAsync(this TestHost host, string path, string expected, HttpStatusCode status = HttpStatusCode.OK, Action<HttpRequestMessage>? configure = null)
    {
        using var request = host.GetRequest(path);

        await host.SendAsync(request, expected, status, configure);
    }

    internal static async Task SendAsync(this TestHost host, string path, HttpMethod method, string body, string contentType, string expected, HttpStatusCode status = HttpStatusCode.OK, Action<HttpRequestMessage>? configure = null)
    {
        using var request = host.GetRequest(path, method);

        request.Content = new StringContent(body, Encoding.UTF8, new MediaTypeHeaderValue(contentType));

        await host.SendAsync(request, expected, status, configure);
    }

    internal static async Task CompressedAsync(this TestHost host, string path, string algorithm)
    {
        using var request = host.GetRequest(path);

        request.Headers.AcceptEncoding.Add(new(algorithm));

        using var response = await host.GetResponseAsync(request);

        Equal(HttpStatusCode.OK, response.StatusCode);
        Equal(algorithm, response.Content.Headers.ContentEncoding.SingleOrDefault());

        var content = await response.Content.ReadAsByteArrayAsync();

        if (content.Length is 0 or > 1024)
        {
            throw new InvalidOperationException($"Expected compressed content but got {content.Length} bytes");
        }
    }

    private static async Task SendAsync(this TestHost host, HttpRequestMessage request, string expected, HttpStatusCode status, Action<HttpRequestMessage>? configure)
    {
        configure?.Invoke(request);

        using var response = await host.GetResponseAsync(request);

        var content = await response.Content.ReadAsStringAsync();

        if (response.StatusCode != status)
        {
            throw new InvalidOperationException($"Expected {request.Method} {request.RequestUri} to return {status} but got {response.StatusCode}: {content}");
        }

        Contains(expected, content);
    }

}
