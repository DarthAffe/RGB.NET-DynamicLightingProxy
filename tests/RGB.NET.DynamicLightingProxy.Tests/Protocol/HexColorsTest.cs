using Microsoft.VisualStudio.TestTools.UnitTesting;
using RGB.NET.DynamicLightingProxy.Protocol;

namespace RGB.NET.DynamicLightingProxy.Tests.Protocol;

[TestClass]
public sealed class HexColorsTest
{
    #region Methods

    [TestMethod]
    public void ColorsAreReadInBothCases()
    {
        byte[] rgb = new byte[6];
        Assert.IsTrue(HexColors.TryDecode("FF00aa01Bc7f", rgb));
        CollectionAssert.AreEqual(new byte[] { 0xFF, 0x00, 0xAA, 0x01, 0xBC, 0x7F }, rgb);

        Assert.IsTrue(HexColors.TryDecode("", []));
    }

    [TestMethod]
    public void ColorsThatDontFitAreRejected()
    {
        byte[] rgb = new byte[6];
        Assert.IsFalse(HexColors.TryDecode("FF00AA", rgb));
        Assert.IsFalse(HexColors.TryDecode("FF00AA00FF00AA", rgb));
        Assert.IsFalse(HexColors.TryDecode("FF00AA00FF0", rgb));
        Assert.IsFalse(HexColors.TryDecode("FF00AA00FFXX", rgb));
        Assert.IsFalse(HexColors.TryDecode("FF00AA 0FF00", rgb));
    }

    [TestMethod]
    public void ColorsAreWrittenInUpperCase()
    {
        Assert.AreEqual("FF00AA01BC7F", HexColors.Encode([0xFF, 0x00, 0xAA, 0x01, 0xBC, 0x7F]));
        Assert.AreEqual("00FF00", HexColors.Encode(0, 255, 0));
    }

    #endregion
}
