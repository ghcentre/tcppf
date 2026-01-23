using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Tcppf.Configuration;
using Tcppf.Exceptions;
using Tcppf.Logging;

namespace Tcppf;

internal partial class ClientHandler
{
    private async ValueTask<ClientSslContainer> ProcessClientSslAsync(string sessionId,
                                                                      Stream stream,
                                                                      ForwardersOptions.TcpListenSsl options,
                                                                      CancellationToken cancellationToken)
    {
        try
        {
            if (!options.Enabled)
            {
                return new ClientSslContainer(stream, null);
            }

            var sslStream = new SslStream(stream, false);
            string certPath = options.CertificatePath ?? throw new InvalidOperationException("No Certificate Path provided.");
            using var cert = X509Certificate2.CreateFromPemFile(certPath, options.PrivateKeyPath);

            var pfxBytes = cert.Export(X509ContentType.Pfx);
            var pfx = X509CertificateLoader.LoadPkcs12(pfxBytes, null);

            TraceServerCertificate(sessionId, pfx);

            var authenticationOptions = new SslServerAuthenticationOptions()
            {
                EnabledSslProtocols = SslProtocols.None,
                ServerCertificate = pfx
            };
            await sslStream.AuthenticateAsServerAsync(authenticationOptions, cancellationToken);
            logger.LogDebugLazy("Session {SessionId} authenticated as server.", () => [sessionId]);

            return new ClientSslContainer(sslStream, pfx);
        }
        catch (Exception exception)
        {
            throw new ServerAuthenticationException(exception);
        }
    }

    private void TraceServerCertificate(string sessionId, X509Certificate? certificate)
    {
        if (!logger.IsEnabled(LogLevel.Trace))
        {
            return;
        }

        if (certificate != null)
        {
            logger.LogTrace(
                "Session {SessionId} server certificate: {Subject}, {Issuer}, from {Start} to {End}",
                sessionId,
                certificate.Subject,
                certificate.Issuer,
                certificate.GetEffectiveDateString(),
                certificate.GetExpirationDateString());
            return;
        }

        logger.LogTrace("Session {SessionId} has no server certificate.", sessionId);
    }

    private class ClientSslContainer(Stream stream, X509Certificate2? certificate) : IDisposable
    {
        public Stream Stream { get; } = stream;

        public X509Certificate2? Certificate { get; } = certificate;

        public void Dispose()
        {
            Stream?.Dispose();
            Certificate?.Dispose();
        }
    }
}
