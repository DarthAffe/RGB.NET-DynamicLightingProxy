# RGB.NET Dynamic Lighting Proxy

A packaged Windows app that lets [RGB.NET](https://github.com/DarthAffe/RGB.NET) and other apps control Dynamic Lighting (HID LampArray) devices in the background.

Windows only hands the background control of LampArrays to packaged apps that declare the `com.microsoft.windows.lighting` app extension and are chosen in Settings › Personalization › Dynamic Lighting › Background light control. Other apps can't open these devices at all, Windows holds them exclusively. The proxy is such an app and offers the devices to other apps over a local named pipe.

It needs Windows 11 23H2 (22631) or newer, tested with 24H2 (26100).

## Install
1. Download `RGB.NET.DynamicLightingProxy_<version>.zip` from the releases and extract it into an empty folder.
2. Run `Install.cmd`. Windows may warn that it's from the internet or unknown ("Windows protected your PC" › More info › Run anyway).
3. Read what it says, compare the thumbprint it shows with the one below and type `yes`. Windows asks for administrator rights once, for the certificate.

It installs the app for you and starts it, then continue with [Setup](#setup). For an update, run `Install.cmd` of the new version. It doesn't ask for administrator rights again as long as the certificate stays the same.

### The certificate
Windows only installs app packages signed with a certificate it trusts. Certificates Windows trusts on its own cost money every year, so the proxy is signed with a self-signed certificate. `Install.cmd` adds it to "Trusted People" of the computer first. That means:
- Windows accepts every app package signed with this certificate as trustworthy, for all users of the computer. Such an app runs with the user's rights, like any other installed program.
- Only the developer has the private key. If it were ever stolen, someone could sign a harmful package that Windows accepts, although it would still have to be opened and installed.
- It can only sign code and isn't added as a root certificate, so it can't vouch for websites or other certificates.
- It stays trusted until it's removed: `Uninstall.cmd` removes the app and the certificate (or `certlm.msc` › Trusted People › Certificates).

| Certificate | Thumbprint | Valid until |
|---|---|---|
| CN=RGB.NET Dynamic Lighting Proxy | `FB6F48419619A80C15F5C182EE05EB4CE2A76C47` | 2031-12-14 |

If `Install.cmd` shows another thumbprint, don't continue: the files aren't the ones of this project.

### Uninstall
Run `Uninstall.cmd` from the zip. It removes the app and, if you want, the certificate. Keep the certificate if other users of the computer use the app.

### Developer Mode
With Developer Mode switched on no certificate is needed:
```
powershell -ExecutionPolicy Bypass -File build.ps1 -Register
```
registers the files in `out\layout`, the proxy runs from there. The `RGB.NET.DynamicLightingProxy` artifact of the CI build is such a layout too, register it with `Add-AppxPackage -Register AppxManifest.xml` in its folder.

## Setup
1. Start "RGB.NET Dynamic Lighting Proxy" from the start menu. It puts an icon into the notification area (Windows hides new icons behind the arrow at first), says so in a notification and starts with Windows from then on. Starting it again from the start menu shows the notification again.
2. Choose the proxy in Settings › Personalization › Dynamic Lighting › Background light control ("Open Dynamic Lighting settings" in its menu goes there).

Without the second step apps can claim the devices, but Windows doesn't show their colors. If "Compatible apps in the foreground always control lighting" is on, an app in the foreground with its own Dynamic Lighting support takes the devices over while it's in front.

## Tray icon
The menu shows the devices with their owner, the connected apps, and:
- **Open Dynamic Lighting settings**
- **Open log**: what the proxy did, the place to look first if something doesn't work.
- **Start with Windows**: grayed if it was switched off in the Task Manager (Startup apps) or by a policy, switch it on there.
- **Quit**: the devices go back to Windows.

A device the proxy holds but that isn't shown for a while (see [Availability](PROTOCOL.md#availability)) shows up as "not shown", and the proxy points to the settings once.

## For apps
Apps talk to the proxy over the named pipe `\\.\pipe\RGB.NET.DynamicLightingProxy` with JSON lines. [PROTOCOL.md](PROTOCOL.md) describes everything needed to write a client, [protocol.schema.json](protocol.schema.json) every message as a JSON Schema.

In short: an app says `hello`, gets all devices with their lamps (positions, keys, color levels) in `welcome`, claims the devices it wants and sends `colors` to them. A device has one owner at a time, so several apps can split the devices. Devices nobody claims show the effect of Windows.

[samples/python/rainbow.py](samples/python/rainbow.py) is a complete client with nothing but the Python standard library.

## Troubleshooting
| Problem | Cause |
|---|---|
| Apps can't connect | The proxy doesn't run, or runs as another user. Only apps of the same user on the same machine can connect. |
| A device is missing | Windows doesn't list it under Dynamic Lighting, so it doesn't support it (or Dynamic Lighting is off for it). |
| A device is claimed but stays dark or shows the effect of Windows | The proxy isn't chosen under Background light control, the device is switched off in the settings, or an app in the foreground took it. The menu shows such a device as "not shown". |
| A device shows the effect of Windows when the app stops | That's intended, devices nobody claims go back to Windows. |
| The proxy quits right after its start | Another signed-in user runs it already. The pipe is the same for all users, so only one of them can run the proxy at a time. The log says so. |

## Development
- `dotnet test` runs the tests of the protocol, the devices and the pipe server.
- `--simulate` starts the proxy with a simulated keyboard and strip instead of the devices of Windows, `--pipe <name>` on another pipe. Both work without the package, the log is in `%LOCALAPPDATA%\RGB.NET.DynamicLightingProxy` then.
- [tests/firmware](tests/firmware/README.md) is a LampArray keyboard for a Raspberry Pi Pico, to test with a real device.

## Releases
Needs the .NET 10 SDK, the Windows SDK (makeappx, signtool) and the C++ build tools of Visual Studio (NativeAOT).
```
powershell -ExecutionPolicy Bypass -File build.ps1
```
builds `out\RGB.NET.DynamicLightingProxy_<version>.zip` (and the same files in `out\release`): the package, signed with the certificate of the releases and timestamped, the certificate without its key, and [Install.cmd / Uninstall.cmd](package/install). Upload the zip to the release and put the thumbprint into its notes.

The certificate's key is in the certificate store of the user who builds (CurrentUser\My) and is what users trust:
- Back it up once, password protected and offline: `Export-PfxCertificate -Cert Cert:\CurrentUser\My\<thumbprint> -FilePath <file>.pfx -Password (Read-Host -AsSecureString)`. Without it, every user has to trust a new certificate.
- Never commit it, upload it or put it into CI.
- If `build.ps1` makes a new certificate (it warns), update the table under [The certificate](#the-certificate).
- [package/AppxManifest.xml](package/AppxManifest.xml) names the certificate as its Publisher. Changing it changes the identity of the package, and users would have to uninstall first.
