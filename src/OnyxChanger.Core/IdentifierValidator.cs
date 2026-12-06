using System.Text.RegularExpressions;

namespace OnyxChanger.Core;

public static partial class IdentifierValidator
{
    [GeneratedRegex("^[0-9A-F]{12}$")]
    private static partial Regex MacPattern();

    [GeneratedRegex("^[A-Za-z0-9-]{1,15}$")]
    private static partial Regex NamePattern();

    /// <summary>Normalises "aa-bb-cc-dd-ee-ff", "AA:BB:..." or "aabbcc..." to 12 upper-case hex digits.</summary>
    public static string NormalizeMac(string mac) =>
        new string(mac.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();

    /// <summary>True for a 12-digit unicast, locally administered MAC that is not all zeros.</summary>
    public static bool IsValidMac(string mac)
    {
        if (!MacPattern().IsMatch(mac)) return false;
        var first = Convert.ToByte(mac[..2], 16);
        var unicast = (first & 0x01) == 0;
        var locallyAdministered = (first & 0x02) != 0;
        return unicast && locallyAdministered && mac != "000000000000";
    }

    /// <summary>NetBIOS-safe computer name: 1–15 letters, digits or hyphens, not only digits, no leading/trailing hyphen.</summary>
    public static bool IsValidComputerName(string name) =>
        NamePattern().IsMatch(name)
        && !name.All(char.IsDigit)
        && !name.StartsWith('-') && !name.EndsWith('-');

    public static bool IsValidAdvertisingId(string id) => Guid.TryParseExact(id, "D", out _);

    /// <summary>"AABBCCDDEEFF" → "AA-BB-CC-DD-EE-FF".</summary>
    public static string FormatMac(string mac)
    {
        var n = NormalizeMac(mac);
        return n.Length == 12 ? string.Join('-', Enumerable.Range(0, 6).Select(i => n.Substring(i * 2, 2))) : mac;
    }
}
