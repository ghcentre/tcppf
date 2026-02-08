using Serilog;

namespace Tcppf.Startup;

internal static class StartupConfiguration
{
    public static void ConfigureSerilog(IServiceProvider services, IConfiguration configuration, LoggerConfiguration loggerConfiguration)
    {
        loggerConfiguration
            .ReadFrom.Configuration(configuration)
            .ReadFrom.Services(services)
            .Enrich.FromLogContext();
    }
}
