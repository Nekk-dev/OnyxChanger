using System.Security.Cryptography;
using System.Text;

namespace OnyxChanger.Core;

/// <summary>Everything that goes into the HWID shown in the app.</summary>
public sealed record IdentitySnapshot(
    string HardwareId,     // hash of board / CPU / disk / system UUID, read only
    string MacAddress,     // the selected adapter's MAC, 12 hex digits
    string ComputerName,   // the name that will be in effect after the next reboot
    string AdvertisingId)  // Windows advertising ID, or empty if none is set
{
    /// <summary>The HWID: a SHA-256 over every component, shown as five groups of five characters.</summary>
    public string Hwid => Fingerprint.Compose(HardwareId, MacAddress, ComputerName, AdvertisingId);
}

public static class Fingerprint
{
    private const string Alphabet = "0123456789ABCDEFGHJKLMNPQRSTUVWXYZ"; // no I or O, they read like 1 and 0

    public static string Compose(params string[] parts)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', parts.Select(p => p.Trim().ToUpperInvariant()))));
        var sb = new StringBuilder(29);
        for (var i = 0; i < 25; i++)
        {
            if (i > 0 && i % 5 == 0) sb.Append('-');
            sb.Append(Alphabet[hash[i] % Alphabet.Length]);
        }
        return sb.ToString();
    }

    /// <summary>Short hash used for the read-only hardware part, so raw serial numbers never appear on screen.</summary>
    public static string HashHardware(IEnumerable<string> values)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', values.Select(v => v.Trim()))));
        return Convert.ToHexString(hash, 0, 8);
    }
}
