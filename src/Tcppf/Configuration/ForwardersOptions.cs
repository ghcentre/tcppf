namespace Tcppf.Configuration;

internal class ForwardersOptions
{
    public const string SectionName = "Forwarders";
    private const int _defaultListenPort = 9797;

    public Dictionary<string, ForwardersTcp> Tcp { get; set; } = [];

    public class ForwardersTcp
    {
        public TcpListen Listen { get; set; } = new();
        public TcpConnect Connect { get; set; } = new();
        public TimeSpan Timeout { get; set; } = System.Threading.Timeout.InfiniteTimeSpan;
    }

    public class TcpListen
    {
        public string Address { get; set; } = "127.0.0.1";
        public int Port { get; set; } = _defaultListenPort;
        public TcpListenSsl Ssl { get; set; } = new();
    }

    public class TcpListenSsl
    {
        public bool Enabled { get; set; } = false;
        public string? CertificatePath { get; set; }
        public string? PrivateKeyPath { get; set; }
    }

    public class TcpConnect
    {
        public string? Host { get; set; }
        public int Port { get; set; }
        public TcpConnectSsl Ssl { get; set; } = new();
    }

    public class TcpConnectSsl
    {
        public bool Enabled { get; set; } = false;
        public bool ValidateCertificate { get; set; } = true;
    }
}
