using Ample.Core.GuardClauses;
using System.Security.Authentication;

namespace Tcppf.Exceptions
{
    internal class ClientAuthenticationException(Exception innerException)
        : AuthenticationException(
            $"Failed authentication as client: {Guard.Against.Null(innerException).Message}",
            innerException);
}
