using System.ComponentModel;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using OnyxChanger.Core;

namespace OnyxChanger.Services;

/// <summary>Reads the read-only hardware IDs and reads/changes the computer name and advertising ID.</summary>
public static partial class SystemIdentity
{
    // ---------- Hardware (read only) ----------

    public static string ReadHardwareId()
    {
        var parts = new List<string>
        {
            Wmi("SELECT SerialNumber FROM Win32_BaseBoard", "SerialNumber"),
            Wmi("SELECT ProcessorId FROM Win32_Processor", "ProcessorId"),
            Wmi("SELECT SerialNumber FROM Win32_DiskDrive WHERE Index = 0", "SerialNumber"),
            Wmi("SELECT UUID FROM Win32_ComputerSystemProduct", "UUID"),
        };
        return Fingerprint.HashHardware(parts);
    }

    private static string Wmi(string query, string property)
    {
        try
        {
            using var searcher = new ManagementObjectSearcher(query);
            foreach (ManagementObject mo in searcher.Get())
                using (mo)
                    if (mo[property]?.ToString() is { Length: > 0 } v) return v.Trim();
        }
        catch (ManagementException) { }
        return "";
    }

    // ---------- Computer name ----------

    private const string PendingNameKey = @"SYSTEM\CurrentControlSet\Control\ComputerName\ComputerName";
    private const string TcpipKey = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters";

    /// <summary>The name Windows will use after the next restart (equals the current name if nothing is pending).</summary>
    public static string PendingComputerName()
    {
        using var tcp = Registry.LocalMachine.OpenSubKey(TcpipKey);
        if (tcp?.GetValue("NV Hostname") is string nv && nv.Length > 0) return nv;
        using var key = Registry.LocalMachine.OpenSubKey(PendingNameKey);
        return key?.GetValue("ComputerName") as string ?? Environment.MachineName;
    }

    public static bool RenamePending() =>
        !string.Equals(PendingComputerName(), Environment.MachineName, StringComparison.OrdinalIgnoreCase);

    public static void SetComputerName(string name, bool validate = true)
    {
        if (validate && !IdentifierValidator.IsValidComputerName(name)) throw new ArgumentException("Computer name failed validation.");
        if (!SetComputerNameEx(ComputerNamePhysicalDnsHostname, name))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (!string.Equals(PendingComputerName(), name, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Windows did not store the new computer name.");
    }

    private const int ComputerNamePhysicalDnsHostname = 5;

    [LibraryImport("kernel32.dll", EntryPoint = "SetComputerNameExW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetComputerNameEx(int type, string name);

    // ---------- Advertising ID ----------

    private const string AdKey = @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo";

    public static string? ReadAdvertisingId()
    {
        using var key = Registry.CurrentUser.OpenSubKey(AdKey);
        return key?.GetValue("Id") as string;
    }

    public static void WriteAdvertisingId(string? id)
    {
        using var key = Registry.CurrentUser.CreateSubKey(AdKey, writable: true);
        if (id is null) key.DeleteValue("Id", throwOnMissingValue: false);
        else
        {
            if (!IdentifierValidator.IsValidAdvertisingId(id)) throw new ArgumentException("Advertising ID failed validation.");
            key.SetValue("Id", id, RegistryValueKind.String);
        }
        if (ReadAdvertisingId() != id) throw new InvalidOperationException("Windows did not store the new advertising ID.");
    }

    public static bool IsAdministrator()
    {
        using var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
        return new System.Security.Principal.WindowsPrincipal(identity).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
    }
}
