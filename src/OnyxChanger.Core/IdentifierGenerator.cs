using System.Security.Cryptography;

namespace OnyxChanger.Core;

/// <summary>Creates random identifiers that look like ordinary ones, so the machine blends in instead of standing out.</summary>
public static class IdentifierGenerator
{
    private const string NameChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    /// <summary>
    /// A random unicast, locally administered MAC address (12 hex digits, no separators).
    /// The second hex digit is always 2, 6, A or E, which every Wi-Fi driver accepts.
    /// </summary>
    public static string NewMacAddress()
    {
        Span<byte> bytes = stackalloc byte[6];
        RandomNumberGenerator.Fill(bytes);
        bytes[0] = (byte)((bytes[0] & 0xFC) | 0x02); // clear multicast bit, set locally administered bit
        return Convert.ToHexString(bytes);
    }

    /// <summary>A random computer name in the same shape Windows uses for new installs, e.g. DESKTOP-7QK2M9A.</summary>
    public static string NewComputerName()
    {
        Span<char> suffix = stackalloc char[7];
        for (var i = 0; i < suffix.Length; i++)
            suffix[i] = NameChars[RandomNumberGenerator.GetInt32(NameChars.Length)];
        // Windows default names always contain a letter in the suffix; make sure ours does too.
        if (!suffix.ContainsAnyInRange('A', 'Z'))
            suffix[RandomNumberGenerator.GetInt32(suffix.Length)] = NameChars[RandomNumberGenerator.GetInt32(26)];
        return "DESKTOP-" + new string(suffix);
    }

    /// <summary>A new advertising ID in the same GUID format Windows writes.</summary>
    public static string NewAdvertisingId() => Guid.NewGuid().ToString("D");
}
