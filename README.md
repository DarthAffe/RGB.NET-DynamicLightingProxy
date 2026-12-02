# RGB.NET Dynamic Lighting Proxy

A packaged Windows app that lets [RGB.NET](https://github.com/DarthAffe/RGB.NET) control Dynamic Lighting (HID LampArray) devices in the background.

Windows only hands the background control of LampArrays to packaged apps that declare the `com.microsoft.windows.lighting` app extension and are chosen in Settings › Personalization › Dynamic Lighting › Background light control. Other apps can't open these devices at all, Windows holds them exclusively. The proxy is such an app and offers the devices to other apps over a local named pipe.

## Status
In development. The proxy speaks the protocol (see below), it has no tray icon yet and runs until its process is ended.
`--simulate` starts it with a simulated keyboard and strip instead of the devices of Windows, `--pipe <name>` on another pipe.

## Protocol
The protocol other apps use to talk to the proxy is described in [PROTOCOL.md](PROTOCOL.md), every message also in [protocol.schema.json](protocol.schema.json).

## Build and install (local)
```
.\build.ps1
```
builds `out\RGB.NET.DynamicLightingProxy.msix`, signed with a self-signed certificate. Trust it once in an admin prompt, then install the package:
```
Import-Certificate -FilePath out\proxy.cer -CertStoreLocation Cert:\LocalMachine\TrustedPeople
Add-AppxPackage out\RGB.NET.DynamicLightingProxy.msix
```
Start "RGB.NET Dynamic Lighting Proxy" from the start menu. It has no window and writes its log to `%TEMP%\RGB.NET.DynamicLightingProxy.log`.
