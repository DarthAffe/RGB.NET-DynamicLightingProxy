using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGB.NET.DynamicLightingProxy.Devices;

namespace RGB.NET.DynamicLightingProxy.Tests.Devices;

[TestClass]
public sealed class KeyUsagesTest
{
    #region Methods

    [TestMethod]
    public void TheScanCodesOfTheMainBlockAreMapped()
    {
        Assert.AreEqual(0x29, KeyUsages.GetUsageOfScanCode(0x01)); // escape
        Assert.AreEqual(0x1E, KeyUsages.GetUsageOfScanCode(0x02)); // 1
        Assert.AreEqual(0x27, KeyUsages.GetUsageOfScanCode(0x0B)); // 0
        Assert.AreEqual(0x04, KeyUsages.GetUsageOfScanCode(0x1E)); // a
        Assert.AreEqual(0x1C, KeyUsages.GetUsageOfScanCode(0x15)); // y on US, z on German
        Assert.AreEqual(0x1D, KeyUsages.GetUsageOfScanCode(0x2C)); // z on US, y on German
        Assert.AreEqual(0x2F, KeyUsages.GetUsageOfScanCode(0x1A)); // [ on US, ü on German
        Assert.AreEqual(0x33, KeyUsages.GetUsageOfScanCode(0x27)); // ; on US, ö on German
        Assert.AreEqual(0x34, KeyUsages.GetUsageOfScanCode(0x28)); // ' on US, ä on German
        Assert.AreEqual(0x35, KeyUsages.GetUsageOfScanCode(0x29)); // ` on US, ^ on German
        Assert.AreEqual(0x31, KeyUsages.GetUsageOfScanCode(0x2B)); // \ on ANSI, # on ISO
        Assert.AreEqual(0x64, KeyUsages.GetUsageOfScanCode(0x56)); // the ISO key next to left shift
        Assert.AreEqual(0x2C, KeyUsages.GetUsageOfScanCode(0x39)); // space
        Assert.AreEqual(0xE0, KeyUsages.GetUsageOfScanCode(0x1D)); // left ctrl
        Assert.AreEqual(0xE5, KeyUsages.GetUsageOfScanCode(0x36)); // right shift
        Assert.AreEqual(0x3A, KeyUsages.GetUsageOfScanCode(0x3B)); // f1
        Assert.AreEqual(0x45, KeyUsages.GetUsageOfScanCode(0x58)); // f12
        Assert.AreEqual(0x68, KeyUsages.GetUsageOfScanCode(0x64)); // f13
        Assert.AreEqual(0x73, KeyUsages.GetUsageOfScanCode(0x76)); // f24
    }

    [TestMethod]
    public void TheKeypadIsMapped()
    {
        Assert.AreEqual(0x53, KeyUsages.GetUsageOfScanCode(0x45)); // num lock
        Assert.AreEqual(0x5F, KeyUsages.GetUsageOfScanCode(0x47)); // 7
        Assert.AreEqual(0x62, KeyUsages.GetUsageOfScanCode(0x52)); // 0
        Assert.AreEqual(0x63, KeyUsages.GetUsageOfScanCode(0x53)); // .
        Assert.AreEqual(0x55, KeyUsages.GetUsageOfScanCode(0x37)); // *
        Assert.AreEqual(0x54, KeyUsages.GetUsageOfScanCode(0xE035)); // /
        Assert.AreEqual(0x58, KeyUsages.GetUsageOfScanCode(0xE01C)); // enter
    }

    [TestMethod]
    public void TheExtendedKeysAreMapped()
    {
        Assert.AreEqual(0x52, KeyUsages.GetUsageOfScanCode(0xE048)); // up
        Assert.AreEqual(0x50, KeyUsages.GetUsageOfScanCode(0xE04B)); // left
        Assert.AreEqual(0x4C, KeyUsages.GetUsageOfScanCode(0xE053)); // delete
        Assert.AreEqual(0xE4, KeyUsages.GetUsageOfScanCode(0xE01D)); // right ctrl
        Assert.AreEqual(0xE6, KeyUsages.GetUsageOfScanCode(0xE038)); // right alt
        Assert.AreEqual(0xE3, KeyUsages.GetUsageOfScanCode(0xE05B)); // left windows
        Assert.AreEqual(0x65, KeyUsages.GetUsageOfScanCode(0xE05D)); // application
        Assert.AreEqual(0x46, KeyUsages.GetUsageOfScanCode(0xE037)); // print screen
        Assert.AreEqual(0x48, KeyUsages.GetUsageOfScanCode(0xE11D)); // pause
    }

    [TestMethod]
    public void TheInternationalKeysAreMapped()
    {
        Assert.AreEqual(0x87, KeyUsages.GetUsageOfScanCode(0x73)); // ro
        Assert.AreEqual(0x88, KeyUsages.GetUsageOfScanCode(0x70)); // katakana/hiragana
        Assert.AreEqual(0x89, KeyUsages.GetUsageOfScanCode(0x7D)); // yen
        Assert.AreEqual(0x8A, KeyUsages.GetUsageOfScanCode(0x79)); // henkan
        Assert.AreEqual(0x8B, KeyUsages.GetUsageOfScanCode(0x7B)); // muhenkan
        Assert.AreEqual(0x90, KeyUsages.GetUsageOfScanCode(0xF2)); // hangul
        Assert.AreEqual(0x91, KeyUsages.GetUsageOfScanCode(0xF1)); // hanja
    }

    [TestMethod]
    public void UnknownScanCodesHaveNoUsage()
    {
        Assert.AreEqual(0, KeyUsages.GetUsageOfScanCode(0));
        Assert.AreEqual(0, KeyUsages.GetUsageOfScanCode(0x54));
        Assert.AreEqual(0, KeyUsages.GetUsageOfScanCode(0x80));
        Assert.AreEqual(0, KeyUsages.GetUsageOfScanCode(0xE001));
        Assert.AreEqual(0, KeyUsages.GetUsageOfScanCode(0xE145));
    }

    [TestMethod]
    public void TheKeysWindowsMapsWrongAreFixed()
    {
        Assert.AreEqual(0x48, KeyUsages.GetUsage(0x13, 0)); // pause
        Assert.AreEqual(0x46, KeyUsages.GetUsage(0x2C, 0)); // print screen
        Assert.AreEqual(0x53, KeyUsages.GetUsage(0x90, 0)); // num lock
    }

    #endregion
}
