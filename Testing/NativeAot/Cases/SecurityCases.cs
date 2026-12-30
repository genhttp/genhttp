using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Modules.Functional;
using GenHTTP.Modules.Security;

namespace GenHTTP.Testing.NativeAot.Cases;

internal static class SecurityCases
{

    internal static void Register(Suite suite)
    {
        suite.Add("HTTPS", async engine =>
        {
            var app = Inline.Create().Get((IRequest request) => request.Header.Protocol.ToString());

            using var certificate = CreateCertificate();

            await using var host = new TestHost(app.Build(), serverEngine: engine);

            var port = TestHost.NextPort();

            host.Host.Bind(IPAddress.Any, (ushort)port, CertificateProvider.From(certificate));

            await host.StartAsync();

            using var client = TestHost.GetClient(ignoreSecurityErrors: true, protocolVersion: HttpVersion.Version20);

            using var response = await client.GetAsync($"https://localhost:{port}/");

            var expected = (engine == ServerEngine.Internal) ? HttpVersion.Version11 : HttpVersion.Version20;

            Check.Equal(HttpStatusCode.OK, response.StatusCode);
            Check.Equal(expected, response.Version);
        });
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var key = RSA.Create(2048);

        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));

        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null, X509KeyStorageFlags.Exportable);
    }

}
