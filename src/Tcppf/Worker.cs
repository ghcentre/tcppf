using Microsoft.Extensions.Options;
using System.Net;
using System.Text.Json;
using Tcppf.Configuration;
using Tcppf.Logging;

namespace Tcppf;

internal class Worker(
        ILogger<Worker> logger,
        IOptions<ForwardersOptions> forwardersOptions,
        Func<IPEndPoint, DnsEndPoint, Listener> listenerFactory)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Starting Worker.");

        var opt = forwardersOptions.Value;
        logger.LogDebugLazy("Options: {Options}", () => [JsonSerializer.Serialize(opt)]);

        var listenerTasks = new List<Task>();

        foreach (var (key, item) in opt.Tcp)
        {
            var listenAddress = IPAddress.Parse(item.Listen.Address);
            var listenEndpoint = new IPEndPoint(listenAddress, item.Listen.Port);

            string connectHost = item.Connect.Host ?? throw new InvalidOperationException("No host to connect to.");
            var connectEndpoint = new DnsEndPoint(connectHost, item.Connect.Port);
           
            var listener = listenerFactory(listenEndpoint, connectEndpoint);
        
            var task = listener.StartAsync(item, cancellationToken);
            listenerTasks.Add(task);

            logger.LogInformationLazy(
                "Started listener {Key} at {ListenEndpoint} connecting to {ConnectEndpoint}.",
                () => [key, listenEndpoint, connectEndpoint]);
        }

        //while (!cancellationToken.IsCancellationRequested)
        //{
        //    logger.LogInformationLazy("Worker running at: {time}", () => [DateTimeOffset.Now]);
        //    await Task.Delay(1000, cancellationToken);
        //}

        await WaitForCancellationAsync(cancellationToken);

        logger.LogDebug("Waiting for all listeners to stop.");
        await Task.WhenAll(listenerTasks);
    }

    private static async Task WaitForCancellationAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
