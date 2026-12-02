# LampArray test firmware

A test device for the proxy: the Pico becomes a HID LampArray (usage page 0x59, the devices of Windows Dynamic Lighting) driving a WS2812 strip. It's only meant for testing and isn't released.

- The strip is on GPIO 8 with 24 LEDs.
- It's a keyboard. The first 19 lamps sit under these keys, in this order: A to J, Y, Z, `[ \ ; ' ``, and the ISO keys non-US # and non-US \ (between left shift and Z). These show whether the key mapping holds across keyboard layouts. The other lamps are accent lamps. The lamps are placed in rows of 8 with 19 mm between them.
- On a plain Pico the onboard LED is one more lamp, a fixed color lamp that can only be dimmed.
- While the device is autonomous (until a host takes over, and again after it handed back) it shows a slow, dim rainbow and the onboard LED breathes.
- The brightness of the strip is capped at 25 %, so 24 LEDs stay within what USB delivers.
- It uses the test id 1209:0001 of pid.codes, which is only meant for testing.

The pin, the number of lamps, the kind and the brightness cap can be changed with `-DLAMP_ARRAY_DEFINES="STRIP_PIN=2;STRIP_LAMPS=30"` (`STRIP_PIN`, `STRIP_LAMPS`, `LAMP_KIND`, `MAX_BRIGHTNESS`), at most 63 strip lamps. A strip shorter than the key list has fewer keys.

## Debug report
Windows holds the LampArray collection exclusively, so nothing else can read it. The firmware therefore has a second, vendor-defined collection (feature report 7, 62 bytes) that Windows leaves alone. It shows what the host did:

| Offset | Content |
|---|---|
| 0 | GET_REPORT count per report id 1–6 (u16 each) |
| 12 | SET_REPORT count per report id 1–6 (u16 each) |
| 24 | reports dropped because of an error (u16) |
| 26 | updates ignored while autonomous (u16) |
| 28 | autonomous mode (u8) |
| 29 | the last report set: id, length, first 12 bytes |
| 43 | the last dropped report: id, length, first 8 bytes |
| 53 | frames sent to the strip (u16) |
| 55 | what lamp 0 shows: R, G, B, intensity |
| 59 | restarts by the watchdog (u8) |
| 60 | what the firmware did when the watchdog restarted it: 0 idle, 1 USB, 2 GET_REPORT, 3 SET_REPORT, 4 rainbow, 5 strip output |
| 61 | the last report id it got before |

A firmware that hangs for a second is restarted by the watchdog. It shows up as unplugged and plugged in again, and the restart is counted until the Pico loses power.

## Build
It needs the pico-sdk 2.3.1, the same setup as the RGB.NET-PicoPi firmware:

```
cmake -S tests/firmware -B build/firmware -G Ninja -DCMAKE_BUILD_TYPE=Release
cmake --build build/firmware
```

Hold BOOTSEL while plugging the Pico in and copy `build/firmware/LampArray.uf2` onto it. If the Pico doesn't show up as a drive, unplug the strip while flashing.

The handling of the reports (`lamp_array.c`) doesn't need the pico-sdk and is tested on the host:

```
cmake -S tests/firmware/tests -B build/firmware-tests
cmake --build build/firmware-tests --config Debug
ctest --test-dir build/firmware-tests -C Debug --output-on-failure
```

`ws2812.pio` is the WS2812 program of the pico-examples and `pico_sdk_import.cmake` the one of the pico-sdk, both BSD-3-Clause.
