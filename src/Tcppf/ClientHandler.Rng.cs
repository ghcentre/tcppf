using Ample.Core.Uuids;
using System.Security.Cryptography;

namespace Tcppf;

internal partial class ClientHandler
{
    private static readonly RandomNumberGenerator _rng = RandomNumberGenerator.Create();

    private static string GetRandomSessionId()
    {
        Span<byte> bytes = stackalloc byte[6];
        _rng.GetBytes(bytes);

        Span<char> chars = stackalloc char[8];
        Convert.TryToBase64Chars(bytes, chars, out _, Base64FormattingOptions.None);
        for (int i = 0; i < chars.Length; i++)
        {
            chars[i] = chars[i] switch
            {
                '+' => '-',
                '/' => '_',
                _ => chars[i]
            };
        }

        return chars.ToString();
    }
}
