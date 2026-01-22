using Ample.Core.Uuids;
using Ample.Streams.Abstractions;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using Tcppf.Configuration;
using Tcppf.Logging;

namespace Tcppf;

internal class ClientHandler(ILogger<ClientHandler> logger,
                             Func<IStreamForwarder> streamForwarderFactory,
                             Func<IInspector> inspectorFactory)
{
    public async Task HandleClientAsync(TcpClient client,
                                        DnsEndPoint connectEndpoint,
                                        ForwardersOptions.TcpListenSsl clientSslOptions,
                                        ForwardersOptions.TcpConnectSsl connectSslOptions,
                                        CancellationToken cancellationToken)
    {
        string sessionId = Guid.NewGuid().ToCompactString();

        try
        {
            logger.LogDebugLazy("Session {SessionId} started.", () => [sessionId]);
            await HandleClientSessionAsync(sessionId, client, connectEndpoint, clientSslOptions, connectSslOptions, cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError("Error handling the session {SessionId}: {Message}", sessionId, exception.Message);
            logger.LogDebugLazy(exception, "Exception in session {SessionId}:", () => [sessionId]);
        }
        finally
        {
            logger.LogDebugLazy("Session {SessionId} ended.", () => [sessionId]);
        }
    }

    private async Task HandleClientSessionAsync(string sessionId,
                                                TcpClient client,
                                                DnsEndPoint connectEndpoint,
                                                ForwardersOptions.TcpListenSsl clientSslOptions,
                                                ForwardersOptions.TcpConnectSsl connectSslOptions,
                                                CancellationToken cancellationToken)
    {
        if (!client.Connected)
        {
            return;
        }

        logger.LogInformationLazy(
            "Session {SessionId} connected from {RemoteEndpoint} to {LocalEndpoint}.",
            () => [sessionId, client.Client.RemoteEndPoint, client.Client.LocalEndPoint]);

        var clientStream = client.GetStream();
        using var clientSslContainer = await ProcessClientSslAsync(sessionId, clientStream, clientSslOptions, cancellationToken);

        var connectAddress = await ResolveHostAsync(connectEndpoint.Host, cancellationToken);
        var connectIpEndpoint = new IPEndPoint(connectAddress, connectEndpoint.Port);

        using var connectClient = new TcpClient();
        await connectClient.ConnectAsync(connectIpEndpoint, cancellationToken);
        logger.LogDebugLazy("Session {SessionId} connected to {Endpoint}.", () => [sessionId, connectIpEndpoint]);

        var connectedStream = connectClient.GetStream();
        using var connectSslContainer = await ProcessConnectSslAsync(sessionId, connectEndpoint.Host, connectedStream, connectSslOptions, cancellationToken);

        var streamForwarder = streamForwarderFactory();
        byte[] serverBuffer = new byte[16384];
        byte[] clientBuffer = new byte[16384];
        var inspector = inspectorFactory();

        try
        {
            await streamForwarder.ForwardBidirectionalAsync(
                sessionId,
                clientSslContainer.Stream,
                connectSslContainer.Stream,
                clientBuffer,
                serverBuffer,
                inspector,
                cancellationToken);
        }
        catch (IOException ioe)
        {
            logger.LogWarning("Session {SessionId} terminated due to exception: {Message}", sessionId, ioe.Message);
            logger.LogDebugLazy(ioe, "Exception which terminated the session {SessionId}:", () => [sessionId]);
        }

        logger.LogInformationLazy(
            "Session {SessionId}: {ClientBytes} byte(s) from client, {ServerBytes} byte(s) from server transferred.",
            () => [sessionId, streamForwarder.ClientToServerBytesTransferred, streamForwarder.ServerToClientBytesTransferred]);
    }

    private static async Task<IPAddress> ResolveHostAsync(string host, CancellationToken cancellationToken)
    {
        var entry = await Dns.GetHostEntryAsync(host, cancellationToken);

        try
        {
            return entry.AddressList.First();
        }
        catch (InvalidOperationException)
        {
            throw;
        }
    }

    private async ValueTask<ClientSslContainer> ProcessClientSslAsync(
        string sessionId,
        Stream stream,
        ForwardersOptions.TcpListenSsl options,
        CancellationToken cancellationToken)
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

        var opt = new SslServerAuthenticationOptions()
        {
            EnabledSslProtocols = SslProtocols.None,
            ServerCertificate = pfx
        };
        await sslStream.AuthenticateAsServerAsync(opt, cancellationToken);
        logger.LogDebugLazy("Session {SessionId} authenticated as server.", () => [sessionId]);

        return new ClientSslContainer(sslStream, pfx);
    }

    private async ValueTask<ConnectSslContainer> ProcessConnectSslAsync(
        string sessionId,
        string hostname,
        Stream stream,
        ForwardersOptions.TcpConnectSsl options,
        CancellationToken cancellationToken)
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
            return sslPolicyErrors == 0;
        }

        var sslStream = new SslStream(stream, false, validateRemoteCert);

        var opt = new SslClientAuthenticationOptions()
        {
            EnabledSslProtocols = SslProtocols.None,
            TargetHost = hostname
        };
        
        await sslStream.AuthenticateAsClientAsync(opt, cancellationToken);
        logger.LogDebugLazy("Session {SessionId} authenticated as client.", () => [sessionId]);

        return new ConnectSslContainer(sslStream);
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

    private class ConnectSslContainer(Stream stream) : IDisposable
    {
        public Stream Stream { get; } = stream;

        public void Dispose()
        {
            Stream?.Dispose();
        }
    }
}
