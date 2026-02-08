using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Xml.Linq;

namespace Tcppf.Startup;

internal static class StartupExtensions
{
    extension(IConfigurationManager configurationManager)
    {
        public IConfigurationManager AddOsSpecificJsonFile()
        {
            var platforms = new[] { OSPlatform.Linux, OSPlatform.Windows, OSPlatform.FreeBSD, OSPlatform.OSX };

            foreach (var platform in platforms)
            {
                if (RuntimeInformation.IsOSPlatform(platform))
                {
                    configurationManager.AddJsonFile($"appsettings.{platform.ToString().ToLowerInvariant()}.json", true);
                    return configurationManager;
                }
            }

            return configurationManager;
        }
    }

    extension(IServiceCollection services)
    {
        public IServiceCollection AddSystemServiceRegistration()
        {
            return Environment.OSVersion.Platform switch
            {
                PlatformID.Win32NT => services.AddWindowsService(),
                PlatformID.Unix => services.AddSystemd(),
                _ => services
            };
        }
    }
}
