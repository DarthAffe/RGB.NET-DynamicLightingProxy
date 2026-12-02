# RGB.NET Dynamic Lighting Proxy

A packaged Windows app that lets [RGB.NET](https://github.com/DarthAffe/RGB.NET) control Dynamic Lighting (HID LampArray) devices in the background.

Windows only hands the background control of LampArrays to packaged apps that declare the `com.microsoft.windows.lighting` app extension and are chosen in Settings › Personalization › Dynamic Lighting › Background light control. Other apps can't open these devices at all, Windows holds them exclusively. The proxy is such an app and offers the devices to other apps over a local named pipe.

## Status
Prototype. It cycles all LampArrays through red, green and blue, and takes one-line commands over the pipe `RGB.NET.DynamicLightingProxy`: `status`, `color <r> <g> <b>`, `cycle`, `quit`. `pipe.ps1` sends one.

## Protocol
The protocol other apps use to talk to the proxy is described in [PROTOCOL.md](PROTOCOL.md), every message also in [protocol.schema.json](protocol.schema.json). The prototype doesn't speak it yet.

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
