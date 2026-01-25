using Ample.Core.Tasks;
using Microsoft.Extensions.Options;
using System.Text.Json;
using Tcppf.Configuration;
using Tcppf.Logging;

namespace Tcppf;

internal class StatisticsWorker(
        ILogger<StatisticsWorker> logger,
        IOptions<ForwardersOptions> forwardersOptions,
        IOptions<StatisticsOptions> statisticsOptions,
        SessionCounter sessionCounter)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var timeout = statisticsOptions.Value.ReportTimeout;
        logger.LogDebugLazy("Statistics options: {Options}", () => [JsonSerializer.Serialize(statisticsOptions.Value)]);

        while (await AmpleTaskExtensions.DelaySafe(timeout, cancellationToken))
        {
            var configuredListeners = forwardersOptions.Value.Tcp;
            var stats = sessionCounter.GetCurrentSessions();
            
            if (stats.Any())
            {
                logger.LogInformation("Session statistics:");
            }

            int activeSessions = 0;
            
            foreach (var group in stats)
            {
                if (!group.Any())
                {
                    continue;
                }

                var config = configuredListeners[group.Key];
                logger.LogInformationLazy(
                    "Listener {Name} at {Address}:{Port}",
                    () => [group.Key, config.Listen.Address, config.Listen.Port]);

                foreach (var item in group)
                {
                    logger.LogInformationLazy(
                        "    Session {SessionId} from {Endpoint}",
                        () => [item.SessionId, item.RemoteEndpoint]);
                    activeSessions++;
                }
            }

            logger.LogInformationLazy(
                "Sessions: {Active} active, {Completed} completed.",
                () => [activeSessions, sessionCounter.CompletedSessions]);
        }
    }
}
