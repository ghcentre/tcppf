using Ample.Core.GuardClauses;
using System.Security.Authentication;

namespace Tcppf.Exceptions
{
    internal class ServerAuthenticationException(Exception innerException)
        : AuthenticationException(
            $"Failed authentication as server: {Guard.Against.Null(innerException).Message}",
            innerException);
}
