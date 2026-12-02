"""Shows a rainbow on every Dynamic Lighting device through the RGB.NET Dynamic Lighting Proxy.

A client of the protocol in PROTOCOL.md, with nothing but the standard library (Python 3.8 or newer, Windows).
Start it while the proxy runs:

    python rainbow.py [--pipe NAME]

Ctrl+C ends it, the devices then go back to Windows.
"""

import argparse
import asyncio
import colorsys
import ctypes
import json
import sys
import time
from ctypes import wintypes

PROTOCOL = 1
CLIENT = "Python rainbow"

# the longest line of the protocol plus its line end
MAX_LINE_LENGTH = 1024 * 1024 + 2

FPS = 30
SPEED = 0.2  # rainbows per second


class Rainbow:
    def __init__(self, reader, writer):
        self.reader = reader
        self.writer = writer
        self.devices = {}  # handle -> device
        self.claiming = set()
        self.claimed = set()

    def send(self, message):
        self.writer.write(json.dumps(message, separators=(",", ":")).encode() + b"\n")

    async def receive(self):
        line = await self.reader.readline()
        if not line:
            raise ConnectionError("The proxy closed the connection.")
        return json.loads(line)

    def claim(self, handle):
        if handle not in self.claiming and handle not in self.claimed:
            self.claiming.add(handle)
            self.send({"type": "claim", "device": handle})

    def add(self, device):
        self.devices[device["device"]] = device
        print(f"Found {device['name']} ({device['kind']}, {len(device['lamps'])} lamps).")
        if device["owner"] is None:
            self.claim(device["device"])

    def name(self, handle):
        device = self.devices.get(handle)
        return device["name"] if device else f"device {handle}"

    async def read(self):
        while True:
            message = await self.receive()
            kind = message.get("type")
            handle = message.get("device")

            if kind == "claimed":
                self.claiming.discard(handle)
                self.claimed.add(handle)
                print(f"Claimed {self.name(handle)}.")
            elif kind == "deviceAdded":
                self.add(message)
            elif kind == "deviceRemoved":
                print(f"{self.name(handle)} is gone.")
                self.devices.pop(handle, None)
                self.claiming.discard(handle)
                self.claimed.discard(handle)
            elif kind == "deviceChanged":
                owner = message["owner"]
                if owner is None and handle in self.devices:
                    # someone else let go of it
                    self.claim(handle)
                elif owner is not None and owner["you"] and message["available"] is False:
                    print(f"{self.name(handle)} isn't shown right now (an app in the foreground, the settings, or the "
                          "proxy isn't picked under Background light control).")
            elif kind == "error":
                self.claiming.discard(handle)
                if message["code"] == "claimed":
                    print(f"{self.name(handle)} is claimed by {message['owner']['client']}, waiting for it.")
                elif message["code"] == "unknownDevice" and handle not in self.devices:
                    pass  # colors that crossed its deviceRemoved
                else:
                    print(f"Error {message['code']}: {message['message']}")
            # everything else (and types newer than this sample) is ignored

    async def draw(self):
        start = time.monotonic()
        while True:
            shift = (time.monotonic() - start) * SPEED
            for handle in list(self.claimed):
                device = self.devices[handle]
                width = device["size"]["width"] or 1
                colors = "".join(hue(lamp["x"] / width + shift) for lamp in device["lamps"])
                self.send({"type": "colors", "device": handle, "colors": colors})
            await self.writer.drain()
            await asyncio.sleep(1 / FPS)


def is_own_pipe(handle):
    """Whether the pipe belongs to the user of this process.

    The name of the pipe isn't reserved, while the proxy doesn't run another user could create it.
    The proxy makes its user the owner of the pipe, so that's checked before anything is sent.
    """
    SE_KERNEL_OBJECT = 6
    OWNER_SECURITY_INFORMATION = 1
    TOKEN_QUERY = 8
    TOKEN_USER = 1

    advapi32 = ctypes.WinDLL("advapi32")
    kernel32 = ctypes.WinDLL("kernel32")
    advapi32.GetSecurityInfo.argtypes = [wintypes.HANDLE, ctypes.c_int, wintypes.DWORD, ctypes.POINTER(ctypes.c_void_p),
                                         ctypes.POINTER(ctypes.c_void_p), ctypes.c_void_p, ctypes.c_void_p, ctypes.POINTER(ctypes.c_void_p)]
    advapi32.GetSecurityInfo.restype = wintypes.DWORD
    advapi32.OpenProcessToken.argtypes = [wintypes.HANDLE, wintypes.DWORD, ctypes.POINTER(wintypes.HANDLE)]
    advapi32.GetTokenInformation.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD, ctypes.POINTER(wintypes.DWORD)]
    advapi32.EqualSid.argtypes = [ctypes.c_void_p, ctypes.c_void_p]
    kernel32.GetCurrentProcess.restype = wintypes.HANDLE
    kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
    kernel32.LocalFree.argtypes = [ctypes.c_void_p]

    owner = ctypes.c_void_p()
    descriptor = ctypes.c_void_p()
    if advapi32.GetSecurityInfo(handle, SE_KERNEL_OBJECT, OWNER_SECURITY_INFORMATION, ctypes.byref(owner), None, None, None, ctypes.byref(descriptor)) != 0:
        return False

    token = wintypes.HANDLE()
    try:
        if not advapi32.OpenProcessToken(kernel32.GetCurrentProcess(), TOKEN_QUERY, ctypes.byref(token)):
            return False

        size = wintypes.DWORD()
        advapi32.GetTokenInformation(token, TOKEN_USER, None, 0, ctypes.byref(size))
        user = ctypes.create_string_buffer(size.value)
        if not advapi32.GetTokenInformation(token, TOKEN_USER, user, size, ctypes.byref(size)):
            return False

        # TOKEN_USER starts with the pointer to the SID of the user
        return bool(advapi32.EqualSid(owner, ctypes.c_void_p.from_buffer(user)))
    finally:
        if token:
            kernel32.CloseHandle(token)
        kernel32.LocalFree(descriptor)


def hue(h):
    r, g, b = colorsys.hsv_to_rgb(h % 1.0, 1.0, 1.0)
    return f"{round(r * 255):02X}{round(g * 255):02X}{round(b * 255):02X}"


async def main(pipe):
    loop = asyncio.get_running_loop()
    reader = asyncio.StreamReader(limit=MAX_LINE_LENGTH)

    # the proactor loop of Windows opens the pipe for overlapped I/O, so reading doesn't block writing
    try:
        transport, protocol = await loop.create_pipe_connection(lambda: asyncio.StreamReaderProtocol(reader), rf"\\.\pipe\{pipe}")
    except FileNotFoundError:
        print("The proxy isn't running.")
        return 1
    writer = asyncio.StreamWriter(transport, protocol, reader, loop)

    try:
        if not is_own_pipe(transport.get_extra_info("pipe").handle):
            print("The pipe belongs to another user, that's not your proxy.")
            return 1

        rainbow = Rainbow(reader, writer)
        rainbow.send({"type": "hello", "protocol": PROTOCOL, "client": CLIENT})
        welcome = await rainbow.receive()
        if welcome.get("type") != "welcome":
            print(f"The proxy refused: {welcome.get('message')}")
            return 1

        print(f"Connected to the proxy {welcome['proxy']}.")
        for device in welcome["devices"]:
            rainbow.add(device)

        await asyncio.gather(rainbow.read(), rainbow.draw())
    except ConnectionError as ex:
        print(ex)
        return 1
    finally:
        writer.close()


if __name__ == "__main__":
    if sys.platform != "win32":
        sys.exit("The proxy only runs on Windows.")

    parser = argparse.ArgumentParser(description="Shows a rainbow on every Dynamic Lighting device.")
    parser.add_argument("--pipe", default="RGB.NET.DynamicLightingProxy", help="the name of the pipe of the proxy")
    arguments = parser.parse_args()

    try:
        sys.exit(asyncio.run(main(arguments.pipe)))
    except KeyboardInterrupt:
        pass
