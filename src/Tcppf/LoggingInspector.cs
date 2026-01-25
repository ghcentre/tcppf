using Ample.Streams;
using Ample.Streams.Abstractions;
using System.Text;
using Tcppf.Logging;

namespace Tcppf;

internal class LoggingInspector(ILogger<LoggingInspector> logger) : IInspector
{
    public ValueTask<InspectionResult> InspectAsync(IInspectionChunk chunk)
    {
        if (!logger.IsEnabled(LogLevel.Trace))
        {
            return ValueTask.FromResult(InspectionResult.Send);
        }

        logger.LogTrace(
            "Inspected {SessionId} {Direction} Chunk# {Serial}: {Length} byte(s).",
            chunk.SessionId, chunk.Direction, chunk.Serial, chunk.Length);

        logger.LogTrace("{Dump}", Dump(chunk.Data, chunk.Length));

        return ValueTask.FromResult(InspectionResult.Send);
    }
    
    private const int _width = 32;
    
    private static string Dump(byte[] bytes, int length)
    {
        var hexBuilder = new StringBuilder(_width * 3);
        var charBuilder = new StringBuilder(_width);
        var finalBuilder = new StringBuilder(Math.Max(1, length * 5 / _width));

        void appendToBuilder()
        {
            if (hexBuilder.Length > 0 || charBuilder.Length > 0)
            {
                finalBuilder.AppendFormat("{0}| {1}{2}", hexBuilder.ToString(), charBuilder.ToString(), Environment.NewLine);
                charBuilder.Clear();
                hexBuilder.Clear();
            }
        }

        for (int i = 0; i < length; i++)
        {
            if (i > 0 && i % _width == 0)
            {
                appendToBuilder();
            }

            char c = (char)bytes[i];
            hexBuilder.AppendFormat("{0:x2} ", (int)c);
            charBuilder.Append(c < 32 ? '.' : c);
        }

        appendToBuilder();

        return finalBuilder.ToString();
    }
}
