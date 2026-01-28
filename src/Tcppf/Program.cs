
using Ample.Streams;
using Ample.Streams.Abstractions;
using Serilog;
using System.Net;
using System.Runtime.InteropServices;
using Tcppf.Configuration;
using Tcppf.Logging;
using Tcppf.Startup;

namespace Tcppf;

public class Program
{
    public static int Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .CreateLogger();

        try
        {
            var builder = Host.CreateApplicationBuilder(args);
            Configure(builder);

            var host = builder.Build();
            PrintBanner(host);
            host.Run();

            return 0;
        }
        catch (Exception exception)
        {
            Log.Fatal(exception, "Host terminated unexpectedly");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    private static void Configure(HostApplicationBuilder builder)
    {
        builder.Configuration.AddOsSpecificJsonFile();

        builder.Services.AddSystemServiceRegistration();

        builder.Services.AddSerilog((sp, cfg) => StartupConfiguration.ConfigureSerilog(sp, builder.Configuration, cfg));

        builder.Services.AddHostedService<ListenerWorker>();
        builder.Services.AddHostedService<StatisticsWorker>();

        builder.Services.Configure<ForwardersOptions>(builder.Configuration.GetSection(ForwardersOptions.SectionName));
        builder.Services.Configure<StatisticsOptions>(builder.Configuration.GetSection(StatisticsOptions.SectionName));

        builder.Services.AddSingleton<SessionCounter>();
        builder.Services.AddSingleton(sp => new Func<IStreamForwarder>(() => new StreamForwarder()));
        builder.Services.AddSingleton(sp => new Func<IInspector>(() => new LoggingInspector(sp.GetRequiredService<ILogger<LoggingInspector>>())));

        builder.Services.AddSingleton(
            sp => new Func<string, ClientHandler>(
                (listenerName) => new ClientHandler(
                    sp.GetRequiredService<ILogger<ClientHandler>>(),
                    listenerName,
                    sp.GetRequiredService<SessionCounter>(),
                    sp.GetRequiredService<Func<IStreamForwarder>>(),
                    sp.GetRequiredService<Func<IInspector>>())));

        builder.Services.AddSingleton(
            sp => new Func<string, IPEndPoint, DnsEndPoint, Listener>(
                (listenerName, localEndPoint, remoteEndPoint) =>
                {
                    var logger = sp.GetRequiredService<ILogger<Listener>>();
                    var forwarderFactory = sp.GetRequiredService<Func<IStreamForwarder>>();
                    var inspectorFactory = sp.GetRequiredService<Func<IInspector>>();
                    var clientHandlerFactory = sp.GetRequiredService<Func<string, ClientHandler>>();
                    return new Listener(
                        logger,
                        listenerName,
                        localEndPoint,
                        remoteEndPoint,
                        clientHandlerFactory);
                }));
    }

    private static void PrintBanner(IHost host)
    {
        using var scope = host.Services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogInformationLazy(
            "Tcppf version {Version} ({Arch}) on {OS}.",
            () => [typeof(Program).Assembly.GetName().Version?.ToString() ?? "unknown",
                   RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant(),
                   Environment.OSVersion.VersionString]);
    }
}
