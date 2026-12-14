using System.Net;

using GenHTTP.Api.Infrastructure;

using GenHTTP.Engine.Boring;

using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;

using GenHTTP.Testing.Acceptance.Engine.Ioxide;

using Host = GenHTTP.Engine.Boring.Host;

namespace GenHTTP.Testing.Acceptance.Engine.Boring;

/// <summary>
/// The Boring engine serves HTTP/1.1 only: a binding that leaves it out is refused, and a client that offers HTTP/2 on a
/// secure port that asked for it as well is answered over HTTP/1.1.
/// </summary>
[TestClass]
public sealed class ProtocolTests
{

    [BoringTestMethod]
    public async Task TestABindingWithoutHttp11IsRefused()
    {
        var port = (ushort)TestHost.NextPort();

        var server = Build().Bind(IPAddress.Loopback, port, HttpProtocols.Http2);

        await Assert.ThrowsExactlyAsync<NotSupportedException>(async () => await server.StartAsync());
    }

    [BoringTestMethod]
    public async Task TestAClientOfferingHttp2IsAnsweredOverHttp11()
    {
        var dir = IoxideCertificates.Isolated();

        var (certificate, key) = IoxideCertificates.Create("localhost", dir);

        var port = (ushort)TestHost.NextPort();

        // A secure binding asks for HTTP/1.1 and HTTP/2 unless told otherwise.
        var server = Build().Bind(IPAddress.Loopback, port, new FileCertificateProvider(certificate, key));

        await server.StartAsync();

        try
        {
            using var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true };

            using var client = new HttpClient(handler)
            {
                DefaultRequestVersion = HttpVersion.Version20,
                DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower
            };

            using var response = await client.GetAsync($"https://localhost:{port}/ok");

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.AreEqual(HttpVersion.Version11, response.Version);
            Assert.AreEqual("ok", await response.Content.ReadAsStringAsync());
        }
        finally
        {
            await server.StopAsync();
        }
    }

    private static IServerHost Build()
        => Host.Create().Handler(Layout.Create().Add("ok", Content.From(Resource.FromString("ok"))));

}
