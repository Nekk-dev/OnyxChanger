using OnyxChanger.Core;
using Xunit;

namespace OnyxChanger.Tests;

public class CoreTests
{
    [Fact]
    public void GeneratedMacs_AreValidAndDistinct()
    {
        var macs = Enumerable.Range(0, 2000).Select(_ => IdentifierGenerator.NewMacAddress()).ToList();
        Assert.All(macs, m => Assert.True(IdentifierValidator.IsValidMac(m), m));
        Assert.All(macs, m => Assert.Contains(m[1], "26AE"));
        Assert.True(macs.Distinct().Count() > 1990);
    }

    [Theory]
    [InlineData("02AABBCCDDEE", true)]
    [InlineData("0EAABBCCDDEE", true)]
    [InlineData("00AABBCCDDEE", false)] // globally administered
    [InlineData("03AABBCCDDEE", false)] // multicast
    [InlineData("02AABBCCDD", false)]
    [InlineData("02aabbccddee", false)]
    public void MacValidation(string mac, bool ok) => Assert.Equal(ok, IdentifierValidator.IsValidMac(mac));

    [Fact]
    public void MacNormalizeAndFormat()
    {
        Assert.Equal("02AABBCCDDEE", IdentifierValidator.NormalizeMac("02-aa-bb-cc-dd-ee"));
        Assert.Equal("02-AA-BB-CC-DD-EE", IdentifierValidator.FormatMac("02:aa:bb:cc:dd:ee"));
    }

    [Fact]
    public void GeneratedComputerNames_AreValid()
    {
        for (var i = 0; i < 2000; i++)
        {
            var n = IdentifierGenerator.NewComputerName();
            Assert.True(IdentifierValidator.IsValidComputerName(n), n);
            Assert.Equal(15, n.Length);
            Assert.StartsWith("DESKTOP-", n);
        }
    }

    [Theory]
    [InlineData("DESKTOP-AB12CD3", true)]
    [InlineData("12345", false)]
    [InlineData("-PC", false)]
    [InlineData("THIS-NAME-IS-TOO-LONG", false)]
    [InlineData("PC_01", false)]
    public void ComputerNameValidation(string name, bool ok) => Assert.Equal(ok, IdentifierValidator.IsValidComputerName(name));

    [Fact]
    public void AdvertisingIdIsGuid() => Assert.True(IdentifierValidator.IsValidAdvertisingId(IdentifierGenerator.NewAdvertisingId()));

    [Fact]
    public void Hwid_IsStableAndChangesWithAnyPart()
    {
        var a = new IdentitySnapshot("HW", "02AABBCCDDEE", "DESKTOP-AAAAAAA", "x");
        Assert.Equal(a.Hwid, (a with { }).Hwid);
        Assert.Matches("^([0-9A-Z]{5}-){4}[0-9A-Z]{5}$", a.Hwid);
        Assert.NotEqual(a.Hwid, (a with { MacAddress = "02AABBCCDDEF" }).Hwid);
        Assert.NotEqual(a.Hwid, (a with { ComputerName = "DESKTOP-BBBBBBB" }).Hwid);
        Assert.NotEqual(a.Hwid, (a with { AdvertisingId = "y" }).Hwid);
    }

    [Fact]
    public void Backup_RoundTrips()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var b = new BackupState { ComputerName = "PC", HasAdvertisingId = true, AdvertisingId = "id" };
        b.AdapterNetworkAddress["{guid}"] = null;
        b.Save(path);
        var r = BackupState.Load(path);
        Assert.Equal("PC", r.ComputerName);
        Assert.True(r.AdapterNetworkAddress.ContainsKey("{guid}"));
        Assert.Null(r.AdapterNetworkAddress["{guid}"]);
        Assert.False(r.IsEmpty);
        File.Delete(path);
    }
}
