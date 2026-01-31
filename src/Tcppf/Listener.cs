using System.Net;
using System.Net.Sockets;
using Tcppf.Configuration;
using Tcppf.Logging;

namespace Tcppf;

internal class Listener(ILogger<Listener> logger,
                        string listenerName,
                        IPEndPoint listenEndpoint,
                        DnsEndPoint connectEndpoint,
                        Func<string, ClientHandler> clientHandlerFactory)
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
            logger.LogError(exception, "Could not start the listener {Name} at {EndPoint}.", listenerName, listenEndpoint);
            return;
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(cancellationToken);
                var clientHandler = clientHandlerFactory(listenerName);
                var clientTask = clientHandler.HandleClientAsync(
                    client,
                    connectEndpoint,
                    options.Listen.Ssl,
                    options.Connect.Ssl,
                    options.Timeout,
                    cancellationToken);
            }
            catch (Exception exception) when (cancellationToken.IsCancellationRequested || exception is OperationCanceledException)
            {
                logger.LogInformationLazy("Canceled listener {Name} at {ListenEndpoint}.", () => [listenerName, listenEndpoint]);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Error handling client.");
            }
        }
    }
}
