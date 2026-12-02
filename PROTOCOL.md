# RGB.NET Dynamic Lighting Proxy — Protocol v1

The proxy owns the Dynamic Lighting (HID LampArray) devices of Windows and lets other apps control them over a local named pipe. This document is everything needed to write such an app. [`protocol.schema.json`](protocol.schema.json) describes every message as a JSON Schema (2020-12).

## Why a proxy
Windows holds LampArray devices exclusively. Apps can only use them through `Windows.Devices.Lights.LampArray`, and an app without package identity only gets them while it's in the foreground. Background control is reserved for a packaged app that the user picks under *Settings › Personalization › Dynamic Lighting › Background light control*. The proxy is such an app, so other apps get the devices through it, in the background, without being packaged themselves.

## Connection
- The pipe is `\\.\pipe\RGB.NET.DynamicLightingProxy`. If it doesn't exist, the proxy isn't running.
- Only processes of the user the proxy runs as can connect, and only from the same machine.
- Any number of clients can be connected at the same time. Each connection is a session of its own.
- The pipe is in byte mode, the messages are framed as described below.

### Checking the proxy
The name of the pipe isn't reserved. While the proxy doesn't run, any process on the machine, also one of another user, can create a pipe with that name and wait for clients. A client should check that it's talking to its own user's proxy:

- **Check the owner before sending anything.** The proxy makes the user it runs as the owner of its pipe, and only that user or an administrator can create a pipe with that owner. Read the owner of the opened pipe with `GetSecurityInfo` (`SE_KERNEL_OBJECT`, `OWNER_SECURITY_INFORMATION`) and compare it with the user of the own process (`TokenUser` of the process token, `WindowsIdentity.GetCurrent().User` in .NET). If they differ, close the pipe and treat the proxy as not running. [`samples/python/rainbow.py`](samples/python/rainbow.py) shows it with `ctypes`.
- **Connect with identification-level security where possible**, so the other end can't act as the client: `SECURITY_SQOS_PRESENT | SECURITY_IDENTIFICATION` in the flags of `CreateFile`, `TokenImpersonationLevel.Identification` for `NamedPipeClientStream` in .NET. Where that can't be set (Python's `asyncio`, for example), the owner check covers it, since a server can only act as a client after it read something from it.

## Framing
- Every message is one JSON object on one line, UTF-8 without a byte order mark, ended by `\n`. `\r\n` is accepted, empty lines are ignored.
- A line is at most 1 MiB long. The proxy closes the connection after a longer one.
- Every message has a `type`. Field names are case-sensitive and in camelCase.
- **Both sides ignore fields and message types they don't know.** That's how the protocol grows without breaking anyone: newer proxies may add fields and messages, older clients just skip them.

### Values
| Kind | Format |
|---|---|
| Lengths and positions | millimeters, a JSON number (may have decimals) |
| Durations | milliseconds, a JSON number (may have decimals) |
| Colors | `RRGGBB` in hexadecimal, 8 bit per channel. The proxy writes upper case, it accepts both. |
| Device handles | integers, see [Devices](#devices) |

## Session
1. The client sends `hello`. Anything else first closes the connection.
2. The proxy answers with `welcome`, which lists all devices, or with an `error` (`unsupportedProtocol`) and closes the connection.
3. From then on the client sends requests at any time, and the proxy sends replies and events.

Requests are handled in the order they arrive. Every request except `colors` gets exactly one reply: its own reply type, or an `error`. `colors` only gets an `error` if it fails. Events can come between replies at any time.

```json
{"type":"hello","protocol":1,"client":"Artemis"}
{"type":"welcome","protocol":1,"proxy":"1.0.0","devices":[]}
```

A client should read everything the proxy sends, even if it doesn't care about it. The proxy disconnects a client that doesn't read for a while, since its messages pile up.

> **Threading:** on Windows a pipe opened without overlapped I/O handles one read or write at a time, so a blocking read on one thread holds up a write on another. A client that reads on one thread and writes on another has to open the pipe for overlapped I/O: `PipeOptions.Asynchronous` in .NET, `asyncio` (`loop.create_pipe_connection`) in Python, `FILE_FLAG_OVERLAPPED` in C and C++. Node.js, Go and Rust do that on their own.

## Versioning
`protocol` is the major version of this document, currently `1`. It only changes for changes that break existing clients. Additions (new fields, new messages, new values for `kind`, `purposes` and error codes) keep the version. A client sends the version it speaks. If the proxy doesn't support it, the `error` lists the versions it does (`supported`), and the client may connect again with one of them.

## Devices
A device is one LampArray: a keyboard, a mouse, a strip, a case. A physical device can consist of several LampArrays, each one is a device of its own.

| Field | Type | Description |
|---|---|---|
| `device` | integer | The handle of the device. It's used in all messages about it. It's unique while the proxy runs and never used again, so a device that's plugged in again gets a new one. |
| `id` | string | The Windows device interface id. It stays the same across restarts of the proxy and replugs of the same device into the same port (or of any port, if the device has a serial number). Use it to recognize a device, not to address it. |
| `name` | string | The name Windows shows. |
| `vendorId` | integer | The USB/HID vendor id. |
| `productId` | integer | The USB/HID product id. |
| `version` | integer | The hardware version (USB bcdDevice). |
| `kind` | string | `undefined`, `keyboard`, `mouse`, `gameController`, `peripheral`, `scene`, `notification`, `chassis`, `wearable`, `furniture`, `art`, `headset`, `microphone` or `speaker`. Treat a value you don't know as `undefined`. |
| `size` | object | The bounding box of the device: `width`, `height`, `depth`. |
| `minUpdateInterval` | number | The shortest time between two frames the device takes. |
| `available` | boolean or null | Whether the colors sent to the device are shown, see [Availability](#availability). `null` while nobody claims it. |
| `owner` | object or null | Who claimed the device: `client` (the name from its `hello`) and `you` (`true` if it's the session that receives the message). `null` if nobody claims it. |
| `lamps` | array | The lamps in index order, see below. |

### Lamps
| Field | Type | Description |
|---|---|---|
| `x`, `y`, `z` | number | The position of the lamp from the top left front corner of the bounding box. |
| `purposes` | array of strings | What the lamp is for: `control` (under a key or button), `accent`, `branding`, `status`, `illumination`, `presentation`. Empty if the device doesn't say. Treat a value you don't know as unknown. |
| `levels` | object | How many levels each channel has: `red`, `green`, `blue` and `intensity`. Windows maps the 8-bit colors onto them. For a lamp with a `fixedColor` Windows reports 0 for all of them. |
| `fixedColor` | string or null | The color of a lamp that can only be dimmed, `null` for a lamp that can show any color. For such a lamp only the brightness of the color sent counts. |
| `latency` | number | How long the lamp takes to show a new color. |
| `virtualKey` | integer | The Windows virtual key (`VK_…`) of the key the lamp is under, `0` for none. Windows derives it with the keyboard layout, so the same key has a different virtual key in different layouts (`Z` on a US keyboard is `VK_Y` with a German layout). |
| `usage` | integer | The key the lamp is under as a HID keyboard usage (page 0x07), `0` for none. It names the key by its position, like a US keyboard would label it, whatever the layout. The proxy derives it from the virtual key with the default keyboard layout. Usage 0x31 (`\`, ANSI) and 0x32 (`#`, ISO) can't be told apart, both come as 0x31. |

```json
{"type":"deviceAdded","device":3,"id":"\\\\?\\HID#VID_1209&PID_0001&Col01#9&14020e86&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}","name":"RGB.NET LampArray test","vendorId":4617,"productId":1,"version":258,"kind":"keyboard","size":{"width":152,"height":76,"depth":5},"minUpdateInterval":10,"available":null,"owner":null,"lamps":[{"x":9.5,"y":9.5,"z":0,"purposes":["control"],"levels":{"red":255,"green":255,"blue":255,"intensity":1},"fixedColor":null,"latency":2,"virtualKey":65,"usage":4},{"x":9.5,"y":66.5,"z":0,"purposes":["status"],"levels":{"red":0,"green":0,"blue":0,"intensity":0},"fixedColor":"00FF00","latency":2,"virtualKey":0,"usage":0}]}
```

## Claims
A client has to claim a device before it sends colors to it. A device has one owner at a time, the first one that claims it. The claim ends when the owner releases the device or disconnects.

While nobody claims a device the proxy leaves it to Windows, which shows its own effect (Dynamic Lighting's settings). When a client claims it, the device keeps showing what it showed until the first `colors` arrive.

```json
{"type":"claim","device":3}
{"type":"claimed","device":3}
{"type":"release","device":3}
{"type":"released","device":3}
```

The proxy answers a claim once Windows handed the device over to it. That's usually a moment, but it took more than 10 seconds on some devices, for example while Windows still took the device back from an earlier claim. Give a claim that much time before you give up on the proxy. If the device is unplugged meanwhile, the claim is answered with an `error` (`unknownDevice`).

Claiming a device that's yours already is answered with `claimed` again. A claim of a device someone else owns is answered with an `error` (`claimed`) that names the owner. Every claim, release and disconnect sends a `deviceChanged` to all clients, including the owner, so others know when a device becomes free.

## Availability
A claimed device is `available` while Windows shows what its owner sends. It isn't if:
- an app in the foreground took the device (*Compatible apps in the foreground always control lighting*),
- the device or Dynamic Lighting is switched off in the settings,
- the proxy isn't picked under *Background light control*.

The colors are still taken while a device isn't available. Once it is again, the proxy sends the last frame to it, so a client doesn't need to do anything. `available` is `null` while nobody claims the device, since the proxy doesn't hold it then. Changes come as `deviceChanged`.

## Colors
```json
{"type":"colors","device":3,"colors":"FF000000FF000000FF"}
```

`colors` sets all lamps of a device at once: `RRGGBB` for every lamp, in lamp index order, without separators. It has to contain exactly as many colors as the device has lamps.

- There's no reply. A failed `colors` is answered with an `error` that carries `request` and `device`.
- The proxy writes at most one frame per `minUpdateInterval` to a device. If frames come faster, only the newest is written, so a client can send whenever its colors change.
- Only lamps that changed are written, sending the same frame again costs nothing.

## Messages from the client
| Type | Fields | Reply |
|---|---|---|
| `hello` | `protocol` (integer), `client` (string, the name shown to the user and to other clients; the proxy removes control characters and shortens it to 64 characters) | `welcome` |
| `claim` | `device` | `claimed` |
| `release` | `device` | `released` |
| `colors` | `device`, `colors` (string) | none |

## Messages from the proxy
| Type | Fields | When |
|---|---|---|
| `welcome` | `protocol` (integer), `proxy` (string, the version of the proxy), `devices` (array of devices) | the reply to `hello` |
| `claimed` | `device` | the reply to `claim` |
| `released` | `device` | the reply to `release` |
| `deviceAdded` | all fields of a [device](#devices) | a device was plugged in |
| `deviceRemoved` | `device` | a device was unplugged, its claim is gone |
| `deviceChanged` | `device`, `available`, `owner` | the availability or the owner changed |
| `error` | `code` (string), `message` (string), and depending on the error `request` (string), `device` (integer), `owner` (object), `supported` (array of integers) | something went wrong |

`message` is a text for people, don't parse it. The codes:

| Code | Fields | Meaning | Connection |
|---|---|---|---|
| `helloRequired` | | The first message wasn't `hello`. | closed |
| `unsupportedProtocol` | `supported` | The proxy doesn't speak the version from `hello`. | closed |
| `messageTooLong` | | A line was longer than 1 MiB. | closed |
| `invalidMessage` | `request` if known | A line isn't a JSON object, has no `type`, or a field is missing or has the wrong type. Also a second `hello`. | stays |
| `unknownDevice` | `request`, `device` | There's no device with this handle (anymore). | stays |
| `claimed` | `request`, `device`, `owner` | Another client owns the device. | stays |
| `notClaimed` | `request`, `device` | `colors` or `release` for a device the client doesn't own. | stays |
| `invalidColors` | `request`, `device` | `colors` isn't hexadecimal or has the wrong length. | stays |

```json
{"type":"error","code":"claimed","message":"The device is claimed by RGB.NET.","request":"claim","device":3,"owner":{"client":"RGB.NET","you":false}}
{"type":"error","code":"unsupportedProtocol","message":"The proxy speaks protocol 1.","supported":[1]}
```

## Example
A client connects, finds a keyboard with two lamps, makes it red and blue and leaves. `→` is sent by the client, `←` by the proxy (they aren't part of the messages).

```
→ {"type":"hello","protocol":1,"client":"Example"}
← {"type":"welcome","protocol":1,"proxy":"1.0.0","devices":[{"device":1,"id":"…","name":"Keyboard","vendorId":4617,"productId":1,"version":1,"kind":"keyboard","size":{"width":38,"height":19,"depth":5},"minUpdateInterval":10,"available":null,"owner":null,"lamps":[…]}]}
→ {"type":"claim","device":1}
← {"type":"claimed","device":1}
← {"type":"deviceChanged","device":1,"available":true,"owner":{"client":"Example","you":true}}
→ {"type":"colors","device":1,"colors":"FF00000000FF"}
→ {"type":"release","device":1}
← {"type":"released","device":1}
← {"type":"deviceChanged","device":1,"available":null,"owner":null}
```
