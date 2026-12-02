using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace RGB.NET.DynamicLightingProxy.Devices;

/// <summary>
/// Turns the virtual keys Windows binds lamps to back into HID keyboard usages (page 0x07), which name a key by its position.
/// </summary>
/// <remarks>
/// Windows maps the usage a lamp declares to a scan code and that with a keyboard layout to a virtual key. Here it goes back:
/// virtual key → scan code with the same layout → usage. The scan codes are those of set 1, as Windows uses them.
/// Usage 0x31 (\, ANSI) and 0x32 (#, ISO) share scan code 0x2B, it's always 0x31.
/// </remarks>
internal static partial class KeyUsages
{
    #region Constants

    private const uint MAPVK_VK_TO_VSC_EX = 4;
    private const uint SPI_GETDEFAULTINPUTLANG = 0x59;

    private const int VK_PAUSE = 0x13;
    private const int VK_SNAPSHOT = 0x2C;
    private const int VK_NUMLOCK = 0x90;

    // by scan code 0x00 - 0x7F
    private static readonly byte[] USAGES =
    [
        //  0     1     2     3     4     5     6     7     8     9     A     B     C     D     E     F
        0x00, 0x29, 0x1E, 0x1F, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x2D, 0x2E, 0x2A, 0x2B, // 0x00 esc, 1-0, - =, backspace, tab
        0x14, 0x1A, 0x08, 0x15, 0x17, 0x1C, 0x18, 0x0C, 0x12, 0x13, 0x2F, 0x30, 0x28, 0xE0, 0x04, 0x16, // 0x10 q-p, [ ], enter, left ctrl, a s
        0x07, 0x09, 0x0A, 0x0B, 0x0D, 0x0E, 0x0F, 0x33, 0x34, 0x35, 0xE1, 0x31, 0x1D, 0x1B, 0x06, 0x19, // 0x20 d-l, ; ' `, left shift, \, z x c v
        0x05, 0x11, 0x10, 0x36, 0x37, 0x38, 0xE5, 0x55, 0xE2, 0x2C, 0x39, 0x3A, 0x3B, 0x3C, 0x3D, 0x3E, // 0x30 b n m , . /, right shift, kp *, left alt, space, caps, f1-f5
        0x3F, 0x40, 0x41, 0x42, 0x43, 0x53, 0x47, 0x5F, 0x60, 0x61, 0x56, 0x5C, 0x5D, 0x5E, 0x57, 0x59, // 0x40 f6-f10, num lock, scroll lock, kp 7 8 9 - 4 5 6 + 1
        0x5A, 0x5B, 0x62, 0x63, 0x00, 0x00, 0x64, 0x44, 0x45, 0x67, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // 0x50 kp 2 3 0 ., iso \, f11 f12, kp =
        0x00, 0x00, 0x00, 0x00, 0x68, 0x69, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F, 0x70, 0x71, 0x72, 0x00, // 0x60 f13-f23
        0x88, 0x00, 0x00, 0x87, 0x00, 0x00, 0x73, 0x00, 0x00, 0x8A, 0x00, 0x8B, 0x00, 0x89, 0x85, 0x00  // 0x70 katakana/hiragana, ro, f24, henkan, muhenkan, yen, kp , (brazil)
    ];

    // the scan codes with E0 in front
    private static readonly Dictionary<int, int> EXTENDED_USAGES = new()
    {
        [0x1C] = 0x58, // kp enter
        [0x1D] = 0xE4, // right ctrl
        [0x35] = 0x54, // kp /
        [0x37] = 0x46, // print screen
        [0x38] = 0xE6, // right alt
        [0x45] = 0x53, // num lock
        [0x47] = 0x4A, // home
        [0x48] = 0x52, // up
        [0x49] = 0x4B, // page up
        [0x4B] = 0x50, // left
        [0x4D] = 0x4F, // right
        [0x4F] = 0x4D, // end
        [0x50] = 0x51, // down
        [0x51] = 0x4E, // page down
        [0x52] = 0x49, // insert
        [0x53] = 0x4C, // delete
        [0x5B] = 0xE3, // left windows
        [0x5C] = 0xE7, // right windows
        [0x5D] = 0x65, // application
    };

    #endregion

    #region Methods

    /// <summary>
    /// Gets the default keyboard layout of the user, the one Windows binds the lamps with.
    /// </summary>
    /// <returns>The handle of the layout, 0 if it isn't known.</returns>
    public static nint GetDefaultLayout() => SystemParametersInfoW(SPI_GETDEFAULTINPUTLANG, 0, out nint layout, 0) ? layout : 0;

    /// <summary>
    /// Gets the usage of the key the specified virtual key comes from in the specified layout.
    /// </summary>
    /// <param name="virtualKey">The virtual key.</param>
    /// <param name="layout">The keyboard layout Windows used.</param>
    /// <returns>The usage, 0 if it isn't known.</returns>
    public static int GetUsage(int virtualKey, nint layout)
    {
        // the ones the mapping of Windows gets wrong (pause and num lock share 0x45, print screen gives the scan code of sys req)
        switch (virtualKey)
        {
            case VK_PAUSE: return 0x48;
            case VK_SNAPSHOT: return 0x46;
            case VK_NUMLOCK: return 0x53;
        }

        return GetUsageOfScanCode((int)MapVirtualKeyExW((uint)virtualKey, MAPVK_VK_TO_VSC_EX, layout));
    }

    /// <summary>
    /// Gets the usage of the specified scan code (set 1).
    /// </summary>
    /// <param name="scanCode">The scan code, with 0xE0 in the high byte for extended keys.</param>
    /// <returns>The usage, 0 if it isn't known.</returns>
    public static int GetUsageOfScanCode(int scanCode)
    {
        int prefix = scanCode >> 8;
        int code = scanCode & 0xFF;

        return prefix switch
        {
            0 when code < USAGES.Length => USAGES[code],
            0 when code == 0xF1 => 0x91, // hanja (lang 2)
            0 when code == 0xF2 => 0x90, // hangul (lang 1)
            0xE0 => EXTENDED_USAGES.GetValueOrDefault(code),
            0xE1 when code == 0x1D => 0x48, // pause
            _ => 0
        };
    }

    [LibraryImport("user32.dll")]
    private static partial uint MapVirtualKeyExW(uint code, uint mapType, nint layout);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SystemParametersInfoW(uint action, uint param, out nint value, uint winIni);

    #endregion
}
