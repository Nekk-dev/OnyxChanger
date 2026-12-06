using System.Text.Json;

namespace OnyxChanger.Core;

/// <summary>The values Windows had before OnyxChanger first touched them. Written once, kept until Restore.</summary>
public sealed class BackupState
{
    /// <summary>Adapter instance GUID → original NetworkAddress registry value (null = the value did not exist).</summary>
    public Dictionary<string, string?> AdapterNetworkAddress { get; set; } = new();
    public Dictionary<string, string> AdapterNames { get; set; } = new();
    public string? ComputerName { get; set; }
    public string? AdvertisingId { get; set; }
    public bool HasAdvertisingId { get; set; }
    public DateTimeOffset? LastChange { get; set; }
    public string? LastHwid { get; set; }

    public bool IsEmpty => AdapterNetworkAddress.Count == 0 && ComputerName is null && !HasAdvertisingId;

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static BackupState Load(string path)
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<BackupState>(File.ReadAllText(path)) ?? new() : new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
        File.Move(tmp, path, overwrite: true);
    }
}
