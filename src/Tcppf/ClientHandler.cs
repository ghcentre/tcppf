using Ample.Streams.Abstractions;
using Ample.Streams.Exceptions;
using System.Net;
using System.Net.Sockets;
using Tcppf.Configuration;
using Tcppf.Logging;

namespace Tcppf;

internal partial class ClientHandler(ILogger<ClientHandler> logger,
                                     string listenerName,
                                     SessionCounter sessionCounter,
                                     Func<IStreamForwarder> streamForwarderFactory,
                                     Func<IInspector> inspectorFactory)
{
    public async Task HandleClientAsync(TcpClient client,
                                        DnsEndPoint connectEndpoint,
                                        ForwardersOptions.TcpListenSsl clientSslOptions,
                                        ForwardersOptions.TcpConnectSsl connectSslOptions,
                                        TimeSpan timeout,
                                        CancellationToken cancellationToken)
    {
        string sessionId = GetRandomSessionId();

        try
        {
            sessionCounter.RegisterSession(listenerName, sessionId, client.Client.RemoteEndPoint);
            logger.LogDebugLazy("Session {SessionId} started.", () => [sessionId]);
            await HandleClientSessionAsync(
                listenerName,
                sessionId,
                client,
                connectEndpoint,
                clientSslOptions,
                connectSslOptions,
                timeout,
                cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogError("Error handling the session {SessionId}: {Message}", sessionId, exception.GetAllMessages());
            logger.LogDebugLazy(exception, "Exception in session {SessionId}:", () => [sessionId]);
        }
        finally
        {
            sessionCounter.UnregisterSession(sessionId);
            client.Dispose();
            logger.LogDebugLazy("Session {SessionId} ended.", () => [sessionId]);
        }
    }

    private async Task HandleClientSessionAsync(string listenerName,
                                                string sessionId,
                                                TcpClient client,
                                                DnsEndPoint connectEndpoint,
                                                ForwardersOptions.TcpListenSsl clientSslOptions,
                                                ForwardersOptions.TcpConnectSsl connectSslOptions,
                                                TimeSpan timeout,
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
        using var clientSslContainer = await ProcessClientSslAsync(
            sessionId,
            clientStream,
            clientSslOptions,
            timeout,
            cancellationToken);

        var connectAddress = await ResolveHostAsync(connectEndpoint.Host, cancellationToken);
        var connectIpEndpoint = new IPEndPoint(connectAddress, connectEndpoint.Port);

        using var connectClient = new TcpClient();
        await connectClient.ConnectAsync(connectIpEndpoint, cancellationToken);
        logger.LogDebugLazy("Session {SessionId} connected to {Endpoint}.", () => [sessionId, connectIpEndpoint]);

        var connectedStream = connectClient.GetStream();
        using var connectSslContainer = await ProcessConnectSslAsync(
            sessionId,
            connectEndpoint.Host,
            connectedStream,
            connectSslOptions,
            timeout,
            cancellationToken);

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
                timeout,
                inspector,
                cancellationToken);
        }
        catch (ForwardTimeoutException exception)
        {
            logger.LogWarning("Session {SessionId} timed out after {Timeout}.", sessionId, timeout);
            logger.LogDebugLazy(exception, "Exception which timed out the session {SessionId}:", () => [sessionId]);
        }
        catch (OperationCanceledException exception)
        {
            logger.LogWarning("Session {SessionId} canceled: {Message}", sessionId, exception.GetAllMessages());
            logger.LogDebugLazy(exception, "Exception which canceled the session {SessionId}:", () => [sessionId]);
        }
        catch (Exception exception) when (exception is IOException || exception is ForwardException)
        {
            logger.LogWarning("Session {SessionId} terminated: {Message}", sessionId, exception.GetAllMessages());
            logger.LogDebugLazy(exception, "Exception which terminated the session {SessionId}:", () => [sessionId]);
        }

        logger.LogInformationLazy(
            "Session {SessionId} transfers: {ClientBytes} byte(s) from client, {ServerBytes} byte(s) from server.",
            () => [sessionId, streamForwarder.ClientToServerBytesTransferred, streamForwarder.ServerToClientBytesTransferred]);
    }

    private static async Task<IPAddress> ResolveHostAsync(string host, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host, out var ipAddress))
        {
            return ipAddress;
        }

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
}
