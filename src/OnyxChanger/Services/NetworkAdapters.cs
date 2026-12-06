using System.Management;
using System.Net.NetworkInformation;
using Microsoft.Win32;
using OnyxChanger.Core;

namespace OnyxChanger.Services;

public sealed record AdapterInfo(string Id, string Name, string Description, string RegistryPath, bool IsUp, bool IsWireless)
{
    public string Display => $"{Name}  ·  {Description}";
}

/// <summary>
/// Physical network adapters and their MAC address. The MAC is changed through the adapter's standard
/// "NetworkAddress" setting (the same one as Device Manager → Advanced → Network Address), then the adapter is restarted.
/// </summary>
public static class NetworkAdapters
{
    private const string ClassKey = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";
    private const int NcfPhysical = 0x4;

    public static IReadOnlyList<AdapterInfo> List()
    {
        var nics = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.GigabitEthernet)
            .ToDictionary(n => n.Id, StringComparer.OrdinalIgnoreCase);

        var result = new List<AdapterInfo>();
        using var cls = Registry.LocalMachine.OpenSubKey(ClassKey);
        if (cls is null) return result;

        foreach (var sub in cls.GetSubKeyNames().Where(s => s.Length == 4 && s.All(char.IsDigit)))
        {
            using var key = TryOpen(cls, sub);
            if (key?.GetValue("NetCfgInstanceId") is not string id) continue;
            var characteristics = Convert.ToInt32(key.GetValue("Characteristics") ?? 0);
            if ((characteristics & NcfPhysical) == 0) continue;
            if (!nics.TryGetValue(id, out var nic)) continue;
            result.Add(new AdapterInfo(id, nic.Name, key.GetValue("DriverDesc") as string ?? nic.Description,
                $@"{ClassKey}\{sub}", nic.OperationalStatus == OperationalStatus.Up,
                nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211));
        }

        // Connected adapters first, so the one in use is the default choice.
        return result.OrderByDescending(a => a.IsUp).ThenBy(a => a.Name).ToList();
    }

    private static RegistryKey? TryOpen(RegistryKey parent, string name)
    {
        try { return parent.OpenSubKey(name); }
        catch (System.Security.SecurityException) { return null; }
    }

    public static string CurrentMac(string adapterId)
    {
        var nic = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => string.Equals(n.Id, adapterId, StringComparison.OrdinalIgnoreCase));
        return nic?.GetPhysicalAddress().ToString() ?? "";
    }

    public static string? ReadOverride(AdapterInfo adapter)
    {
        using var key = Registry.LocalMachine.OpenSubKey(adapter.RegistryPath);
        return key?.GetValue("NetworkAddress") as string;
    }

    /// <summary>Sets (or with null, removes) the adapter's NetworkAddress override.</summary>
    public static void WriteOverride(AdapterInfo adapter, string? mac)
    {
        using var key = Registry.LocalMachine.OpenSubKey(adapter.RegistryPath, writable: true)
                        ?? throw new InvalidOperationException("Adapter settings could not be opened.");
        if (mac is null) key.DeleteValue("NetworkAddress", throwOnMissingValue: false);
        else key.SetValue("NetworkAddress", mac, RegistryValueKind.String);
    }

    /// <summary>Disables and re-enables the adapter so the driver picks up the new address, then waits for it to report one.</summary>
    public static async Task RestartAsync(AdapterInfo adapter, CancellationToken ct = default)
    {
        await Task.Run(() =>
        {
            using var searcher = new ManagementObjectSearcher($"SELECT * FROM Win32_NetworkAdapter WHERE GUID = '{adapter.Id}'");
            foreach (ManagementObject mo in searcher.Get())
            {
                using (mo)
                {
                    mo.InvokeMethod("Disable", null);
                    Thread.Sleep(1500);
                    mo.InvokeMethod("Enable", null);
                }
            }
        }, ct);

        // The interface reappears a moment after Enable returns.
        for (var i = 0; i < 20 && string.IsNullOrEmpty(CurrentMac(adapter.Id)); i++)
            await Task.Delay(500, ct);
    }

    /// <summary>Writes a new MAC, restarts the adapter and checks the driver really uses it. Returns the MAC in effect.</summary>
    public static async Task<string> ChangeAsync(AdapterInfo adapter, string newMac, CancellationToken ct = default)
    {
        if (!IdentifierValidator.IsValidMac(newMac)) throw new ArgumentException("Generated MAC failed validation.");
        var previous = ReadOverride(adapter);
        WriteOverride(adapter, newMac);
        await RestartAsync(adapter, ct);

        var now = IdentifierValidator.NormalizeMac(CurrentMac(adapter.Id));
        if (now == newMac) return now;

        // Some drivers (often Wi-Fi) ignore the setting. Put things back as they were and say so.
        WriteOverride(adapter, previous);
        await RestartAsync(adapter, ct);
        throw new InvalidOperationException($"{adapter.Description} does not accept a custom MAC address.");
    }
}
