using System.Net;
using System.Net.Sockets;
using Tcppf.Configuration;
using Tcppf.Logging;

namespace Tcppf;

internal class Listener(ILogger<Listener> logger,
                        IPEndPoint listenEndpoint,
                        DnsEndPoint connectEndpoint,
                        Func<ClientHandler> clientHandlerFactory)
{
    public async Task StartAsync(ForwardersOptions.ForwardersTcp options, CancellationToken cancellationToken)
    {
        var listener = new TcpListener(listenEndpoint);

        try
        {
            listener.Start();
            cancellationToken.Register(listener.Stop);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Could not start the listener at {EndPoint}.", listenEndpoint);
            return;
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(cancellationToken);
                var clientHandler = clientHandlerFactory();
                var clientTask = clientHandler.HandleClientAsync(
                    client,
                    connectEndpoint,
                    options.Listen.Ssl,
                    options.Connect.Ssl,
                    cancellationToken);
            }
            catch (SocketException) when (cancellationToken.IsCancellationRequested)
            {
                LogCanceled();
            }
            catch (OperationCanceledException)
            {
                LogCanceled();
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Error handling client.");
            }
        }
    }

    private void LogCanceled()
    {
        logger.LogInformationLazy("Canceled listener at {ListenEndpoint}.", () => [listenEndpoint]);
    }
}
