namespace Tcppf.Configuration;

internal class StatisticsOptions
{
    public const string SectionName = "Statistics";

    public TimeSpan ReportTimeout { get; set; } = TimeSpan.FromMinutes(5);
}
