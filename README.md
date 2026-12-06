# OnyxChanger

A small Windows utility from the ONYX family that changes the identifiers used to **track and fingerprint your PC**:

| Identifier | Who sees it | How it is changed |
|---|---|---|
| **MAC address** | Routers, Wi-Fi hotspots, other devices on the network | The adapter's standard *Network Address* setting gets a random, locally administered unicast MAC. The adapter then restarts and the new address is read back to confirm it. |
| **Computer name** | The local network (NetBIOS / mDNS), Windows telemetry | Set to a random `DESKTOP-XXXXXXX` name like a fresh Windows install. Takes effect after a restart. |
| **Advertising ID** | Apps that build an advertising profile | Replaced with a new random ID. |

The **HWID** in the app is a SHA-256 fingerprint built from those identifiers plus a hashed hardware ID (board, CPU, disk, system UUID). The hardware part is shown for reference only and is **never modified**. OnyxChanger is a privacy tool. It does not spoof disk, SMBIOS, CPU or TPM serials and does nothing at driver level.

## Use

1. Download `OnyxChanger.exe` from the latest release (or the *Build* workflow's artifact).
2. Run it. Windows asks for administrator rights, which changing a MAC address and computer name requires.
3. Tick the identifiers you want changed, pick the network adapter, and press **CHANGE HWID**.
4. **Restore originals** puts back exactly what you had before the first change.

The originals are saved once, before anything is touched, in `%LocalAppData%\OnyxChanger\backup.json`.

Notes:
- The network drops for a few seconds while the adapter restarts.
- Some Wi-Fi drivers ignore custom MAC addresses. OnyxChanger detects this, puts the adapter back as it was and tells you. For Wi-Fi you can also turn on *Settings → Network & internet → Wi-Fi → Random hardware addresses*.

## Build

```
dotnet test tests/OnyxChanger.Tests
dotnet publish src/OnyxChanger/OnyxChanger.csproj -c Release -r win-x64 -o publish
```

Produces a single self-contained `publish/OnyxChanger.exe` (.NET 10, WPF). Pushing a `v*` tag builds the exe and attaches it to a GitHub release.

## Layout

- `src/OnyxChanger.Core`: generation, validation, fingerprint and backup logic (cross-platform, unit tested)
- `src/OnyxChanger`: the WPF window, theme and the Windows services (adapters, computer name, advertising ID)
- `tests/OnyxChanger.Tests`: xUnit tests
