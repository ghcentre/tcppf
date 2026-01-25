using System.Text;

namespace Tcppf;

internal static class ExceptionExtensions
{
    extension(Exception exception)
    {
        public string GetAllMessages()
        {
            ArgumentNullException.ThrowIfNull(exception);

            var sb = new StringBuilder();
            Exception? currentException = exception;
            
            while (currentException != null)
            {
                if (sb.Length > 0)
                {
                    sb.Append(Environment.NewLine);
                    sb.Append("---> ");
                }
                sb.Append(currentException.Message);
                currentException = currentException.InnerException;
            }

            return sb.ToString();
        }
    }
}
