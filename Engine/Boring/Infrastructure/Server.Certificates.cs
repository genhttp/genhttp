using global::Boring.Tls;

using Microsoft.Extensions.Logging;

namespace GenHTTP.Engine.Boring.Infrastructure;

/// <summary>Replacing the certificates of a server that is already serving.</summary>
public sealed partial class Server
{
    private static readonly Dictionary<string, TlsCertificate> NoHosts = [];

    private readonly Lock _reload = new();

    /// <summary>
    /// Asks every bound certificate provider again and installs what it answers with, without dropping a connection.
    /// </summary>
    /// <remarks>
    /// Connections already established keep the certificate they were handshaken with; the next handshake gets the new one.
    /// A port whose provider answers with something that cannot be loaded keeps its previous certificate, and the call
    /// throws once every other port has been replaced.
    /// </remarks>
    public void ReloadCertificates()
    {
        var services = _tlsServices;

        if (!Running || services == null)
        {
            throw new InvalidOperationException(
                "There are no certificates to rotate: this server either has no secure endpoint or is not running.");
        }

        lock (_reload)
        {
            var rotations = ResolveRotations(services);

            Publish(services, rotations);

            _logger.LogInformation("Replaced the certificates on {TcpPorts} TCP port(s)", rotations.Count);
        }
    }

    // What each secure port should serve now.
    private List<CertificateRotation> ResolveRotations(Dictionary<ushort, TlsService> services)
    {
        var rotations = new List<CertificateRotation>();

        foreach (var endPoint in SecureEndPoints)
        {
            if (!services.ContainsKey(endPoint.Port))
            {
                continue;
            }

            var port = endPoint.Port;

            var certificate = ResolveDefaultCertificate(endPoint, endPoint.ResolveFiles(), port)
                ?? throw new InvalidOperationException(
                    $"The provider on port {port} no longer answers with a certificate. The port still serves the one it had.");

            var byHost = ResolveHostCertificates(endPoint.ResolveHosts(), port);

            RequireFiles(certificate, port, "The default certificate");

            foreach (var (host, hostCertificate) in byHost ?? NoHosts)
            {
                RequireFiles(hostCertificate, port, $"The certificate for {host}");
            }

            rotations.Add(new CertificateRotation(port, certificate, byHost));
        }

        return rotations;
    }

    // Installs the resolved sets, collecting failures rather than stopping half way.
    private void Publish(Dictionary<ushort, TlsService> services, List<CertificateRotation> rotations)
    {
        List<Exception>? failures = null;

        foreach (var rotation in rotations)
        {
            try
            {
                services[rotation.Port].ReplaceCertificates(rotation.Default, rotation.ByHost);
            }
            catch (Exception e)
            {
                _logger.LogError(e, "Port {Port} kept its previous certificate", rotation.Port);

                (failures ??= []).Add(e);
            }
        }

        if (failures != null)
        {
            throw new InvalidOperationException(
                $"{failures.Count} of the server's secure ports refused the new certificates and still serve the previous ones; "
                + "the rest were replaced. See the inner exceptions, and the errors logged against each port.",
                new AggregateException(failures));
        }
    }

    // Refuses a rotation naming a file that is not there yet, before anything is published.
    private static void RequireFiles(TlsCertificate certificate, ushort port, string what)
    {
        if (certificate.CertificatePath != null && !File.Exists(certificate.CertificatePath))
        {
            throw new InvalidOperationException($"{what} on port {port} names a certificate file that does not exist: {certificate.CertificatePath}");
        }

        if (certificate.KeyPath != null && !File.Exists(certificate.KeyPath))
        {
            throw new InvalidOperationException($"{what} on port {port} names a key file that does not exist: {certificate.KeyPath}");
        }
    }

    /// <summary>What one port should serve once a rotation is published.</summary>
    private sealed record CertificateRotation(ushort Port, TlsCertificate Default, IReadOnlyDictionary<string, TlsCertificate>? ByHost);
}
