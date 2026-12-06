using System.IO;
using OnyxChanger.Core;

namespace OnyxChanger.Services;

public sealed record ChangeOptions(AdapterInfo? Adapter, bool Mac, bool ComputerName, bool AdvertisingId);

public sealed record ChangeResult(IdentitySnapshot Snapshot, IReadOnlyList<string> Changed, IReadOnlyList<string> Failed, bool RebootNeeded);

/// <summary>Reads the current identity, applies changes after backing up the originals, and restores them.</summary>
public sealed class IdentityService
{
    public static string BackupPath { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OnyxChanger", "backup.json");

    private string? _hardwareId;

    public BackupState Backup { get; private set; } = BackupState.Load(BackupPath);

    public IdentitySnapshot Read(AdapterInfo? adapter)
    {
        _hardwareId ??= SystemIdentity.ReadHardwareId();
        return new IdentitySnapshot(
            _hardwareId,
            adapter is null ? "" : IdentifierValidator.NormalizeMac(NetworkAdapters.CurrentMac(adapter.Id)),
            SystemIdentity.PendingComputerName(),
            SystemIdentity.ReadAdvertisingId() ?? "");
    }

    public async Task<ChangeResult> ChangeAsync(ChangeOptions options)
    {
        var changed = new List<string>();
        var failed = new List<string>();
        var reboot = false;

        if (options.Mac && options.Adapter is { } adapter)
        {
            try
            {
                if (!Backup.AdapterNetworkAddress.ContainsKey(adapter.Id))
                {
                    Backup.AdapterNetworkAddress[adapter.Id] = NetworkAdapters.ReadOverride(adapter);
                    Backup.AdapterNames[adapter.Id] = adapter.Description;
                    Backup.Save(BackupPath);
                }
                await NetworkAdapters.ChangeAsync(adapter, IdentifierGenerator.NewMacAddress());
                changed.Add("MAC address");
            }
            catch (Exception ex) { failed.Add($"MAC address: {ex.Message}"); }
        }

        if (options.ComputerName)
        {
            try
            {
                if (Backup.ComputerName is null)
                {
                    Backup.ComputerName = SystemIdentity.PendingComputerName();
                    Backup.Save(BackupPath);
                }
                SystemIdentity.SetComputerName(IdentifierGenerator.NewComputerName());
                changed.Add("Computer name");
                reboot = true;
            }
            catch (Exception ex) { failed.Add($"Computer name: {ex.Message}"); }
        }

        if (options.AdvertisingId)
        {
            try
            {
                if (!Backup.HasAdvertisingId)
                {
                    Backup.AdvertisingId = SystemIdentity.ReadAdvertisingId();
                    Backup.HasAdvertisingId = true;
                    Backup.Save(BackupPath);
                }
                SystemIdentity.WriteAdvertisingId(IdentifierGenerator.NewAdvertisingId());
                changed.Add("Advertising ID");
            }
            catch (Exception ex) { failed.Add($"Advertising ID: {ex.Message}"); }
        }

        var snapshot = Read(options.Adapter);
        if (changed.Count > 0)
        {
            Backup.LastChange = DateTimeOffset.Now;
            Backup.LastHwid = snapshot.Hwid;
            Backup.Save(BackupPath);
        }
        return new ChangeResult(snapshot, changed, failed, reboot || SystemIdentity.RenamePending());
    }

    /// <summary>Writes back every original value and forgets the backup.</summary>
    public async Task<IReadOnlyList<string>> RestoreAsync()
    {
        var failed = new List<string>();
        var adapters = NetworkAdapters.List();

        foreach (var (id, original) in Backup.AdapterNetworkAddress.ToList())
        {
            try
            {
                var adapter = adapters.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));
                if (adapter is null) continue; // adapter removed since; nothing left to restore
                NetworkAdapters.WriteOverride(adapter, original);
                await NetworkAdapters.RestartAsync(adapter);
                Backup.AdapterNetworkAddress.Remove(id);
            }
            catch (Exception ex) { failed.Add($"MAC address: {ex.Message}"); }
        }

        if (Backup.ComputerName is { } name)
        {
            try { SystemIdentity.SetComputerName(name, validate: false); Backup.ComputerName = null; }
            catch (Exception ex) { failed.Add($"Computer name: {ex.Message}"); }
        }

        if (Backup.HasAdvertisingId)
        {
            try { SystemIdentity.WriteAdvertisingId(Backup.AdvertisingId); Backup.HasAdvertisingId = false; Backup.AdvertisingId = null; }
            catch (Exception ex) { failed.Add($"Advertising ID: {ex.Message}"); }
        }

        if (failed.Count == 0)
        {
            Backup = new BackupState();
            try { File.Delete(BackupPath); } catch (IOException) { }
        }
        else Backup.Save(BackupPath);

        return failed;
    }
}
