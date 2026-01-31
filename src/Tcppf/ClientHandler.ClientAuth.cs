using Ample.Core.Tasks;
using System.Net.Security;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Tcppf.Configuration;
using Tcppf.Exceptions;
using Tcppf.Logging;

namespace Tcppf;

internal partial class ClientHandler
{
    private async ValueTask<ConnectSslContainer> ProcessConnectSslAsync(string sessionId,
                                                                        string hostname,
                                                                        Stream stream,
                                                                        ForwardersOptions.TcpConnectSsl options,
                                                                        TimeSpan timeout,
                                                                        CancellationToken cancellationToken)
    {
        try
        {
            if (!options.Enabled)
            {
                return new ConnectSslContainer(stream);
            }

            bool validateRemoteCert(object sender, X509Certificate? certificate, X509Chain? chain, SslPolicyErrors sslPolicyErrors)
            {
                if (!options.ValidateCertificate)
                {
                    return true;
                }

                TraceValidationCertificates(sessionId, certificate, chain, sslPolicyErrors);

                bool success = sslPolicyErrors == 0;
                if (!success)
                {
                    logger.LogDebugLazy(
                        "Session {SessionId} failed remote SSL certificate validation with {Errors}",
                        () => [sessionId, sslPolicyErrors]);
                }

                return sslPolicyErrors == 0;
            }

            var sslStream = new SslStream(stream, false, validateRemoteCert);

            var authenticationOptions = new SslClientAuthenticationOptions()
            {
                EnabledSslProtocols = SslProtocols.None,
                TargetHost = hostname
            };

            await AuthenticateAsClientWithTimeoutAsync(sslStream, authenticationOptions, timeout, cancellationToken); 
            logger.LogDebugLazy("Session {SessionId} authenticated as client.", () => [sessionId]);

            return new ConnectSslContainer(sslStream);
        }
        catch (Exception exception)
        {
            throw new ClientAuthenticationException(exception);
        }
    }

    private static async Task AuthenticateAsClientWithTimeoutAsync(SslStream sslStream,
                                                                   SslClientAuthenticationOptions authenticationOptions,
                                                                   TimeSpan timeout,
                                                                   CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var delayTask = Task.DelaySafe(timeout, cancellationToken);
        var authTask = sslStream.AuthenticateAsClientAsync(authenticationOptions, cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        cts.Token.ThrowIfCancellationRequested();
        
        var completedTask = await Task.WhenAny(authTask, delayTask);
        if (completedTask == authTask)
        {
            cts.Cancel();
            await completedTask;
            return;
        }

        throw new TimeoutException($"SSL client authentication timed out after {timeout}.");
    }

    private void TraceValidationCertificates(string sessionId,
                                             X509Certificate? certificate,
                                             X509Chain? chain,
                                             SslPolicyErrors sslPolicyErrors)
    {
        if (!logger.IsEnabled(LogLevel.Trace))
        {
            return;
        }

        if (certificate != null)
        {
            logger.LogTrace(
                "Session {SessionId} remote certificate: {Subject}, {Issuer}, from {Start} to {End}",
                sessionId,
                certificate.Subject,
                certificate.Issuer,
                certificate.GetEffectiveDateString(),
                certificate.GetExpirationDateString());
        }
        else
        {
            logger.LogTrace("Session {SessionId} has no remote certificate.", sessionId);
        }

        if (chain != null)
        {
            foreach (var chainElement in chain.ChainElements)
            {
                logger.LogTrace(
                    "Session {SessionId} chain element: {Subject}, {Issuer}, from {Start} to {End}, {Status}",
                    sessionId,
                    chainElement.Certificate.Subject,
                    chainElement.Certificate.Issuer,
                    chainElement.Certificate.GetEffectiveDateString(),
                    chainElement.Certificate.GetExpirationDateString(),
                    string.Join(", ", chainElement.ChainElementStatus.Select(s => s.Status.ToString())));
            }
        }
        else
        {
            logger.LogTrace("Session {SessionId} has no certificate chain.", sessionId);
        }

        logger.LogTrace("Session {SessionId} SSL policy errors: {Errors}", sessionId, sslPolicyErrors);
    }


    private class ConnectSslContainer(Stream stream) : IDisposable
    {
        public Stream Stream { get; } = stream;

        public void Dispose()
        {
            Stream?.Dispose();
        }
    }
}
