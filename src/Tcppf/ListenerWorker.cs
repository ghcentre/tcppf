using Ample.Core.Tasks;
using Microsoft.Extensions.Options;
using System.Net;
using System.Text.Json;
using Tcppf.Configuration;
using Tcppf.Exceptions;
using Tcppf.Logging;

namespace Tcppf;

internal class ListenerWorker(
        ILogger<ListenerWorker> logger,
        IOptions<ForwardersOptions> forwardersOptions,
        Func<string, IPEndPoint, DnsEndPoint, Listener> listenerFactory)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Starting Worker.");

        var opt = forwardersOptions.Value;
        logger.LogDebugLazy("Listener options: {Options}", () => [JsonSerializer.Serialize(opt)]);

        var listenerTasks = new List<Task>();

        foreach (var (key, item) in opt.Tcp)
        {
            var listenAddress = IPAddress.Parse(item.Listen.Address);
            var listenEndpoint = new IPEndPoint(listenAddress, item.Listen.Port);

            string connectHost =
                item.Connect.Host
                ?? throw new InvalidConfigurationException($"No host specified to connect to in '{key}' configuration section.");
            var connectEndpoint = new DnsEndPoint(connectHost, item.Connect.Port);
           
            var listener = listenerFactory(key, listenEndpoint, connectEndpoint);
        
            var task = listener.StartAsync(item, cancellationToken);
            listenerTasks.Add(task);

            logger.LogInformationLazy(
                "Started listener {Key} at {ListenEndpoint} connecting to {ConnectEndpoint}.",
                () => [key, listenEndpoint, connectEndpoint]);
        }

        await AmpleTaskExtensions.DelaySafe(Timeout.InfiniteTimeSpan, cancellationToken);

        logger.LogDebug("Waiting for all listeners to stop.");
        await Task.WhenAll(listenerTasks);
    }
}
