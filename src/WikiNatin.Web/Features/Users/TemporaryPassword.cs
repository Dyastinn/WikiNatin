using System.Security.Cryptography;

namespace WikiNatin.Web.Features.Users;

public static class TemporaryPassword
{
    // Without letters and digits that look alike, because people read it out loud or copy it by hand.
    private const string Characters = "abcdefghjkmnpqrstuvwxyz23456789";

    // Such as "k7mp-x2dn-9ehw-qr4t".
    public static string Create() =>
        string.Join('-', RandomNumberGenerator.GetString(Characters, 16).Chunk(4).Select(part => new string(part)));
}
