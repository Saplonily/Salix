using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Salix.Tests;

[TestClass]
public sealed class ColorTests
{
    [TestMethod]
    public void Color_HasFourFloatLayoutAndValueSemantics()
    {
        Color color = new(0.1f, 0.2f, 0.3f, 0.4f);
        Assert.AreEqual(16, Marshal.SizeOf<Color>());
        Assert.AreEqual(color, Color.FromVector4(new Vector4(0.1f, 0.2f, 0.3f, 0.4f)));
        Assert.AreEqual(new Vector4(0.1f, 0.2f, 0.3f, 0.4f), color.ToVector4());
        Assert.AreEqual(color.GetHashCode(), new Color(0.1f, 0.2f, 0.3f, 0.4f).GetHashCode());
    }

    [TestMethod]
    public void Color_ConvertsRgbaAndHtmlForms()
    {
        Color packed = Color.FromRgba(0xFF800080);
        Assert.AreEqual(1f, packed.R);
        Assert.AreEqual(128 / 255f, packed.G);
        Assert.AreEqual(0f, packed.B);
        Assert.AreEqual(128 / 255f, packed.A);
        Assert.AreEqual(new Color(1, 0x22 / 255f, 0x33 / 255f, 0x44 / 255f), Color.FromHtml("#f234"));
        Assert.AreEqual("FF223344", Color.FromHtml("#ff223344").ToHexString());
        Assert.AreEqual(new Color(1, 0x22 / 255f, 0x33 / 255f, 0x44 / 255f), Color.FromHexString("FF223344"));
        Assert.AreEqual(new Color(1, 0x22 / 255f, 0x33 / 255f, 1), Color.FromHexString("FF2233".AsSpan()));
        Assert.ThrowsExactly<FormatException>(() => Color.FromHexString("#FF2233"));
        Assert.ThrowsExactly<FormatException>(() => Color.FromHexString("FFF"));
        Assert.AreEqual(Color.FromHtml("#ff223344"), Color.FromHtml("#ff223344".AsSpan()));
        Assert.IsTrue(Color.TryParseHtml("#f234".AsSpan(), out Color spanColor));
        Assert.AreEqual(Color.FromHtml("#f234"), spanColor);
        Assert.IsFalse(Color.TryParseHtml("#12xz", out _));
    }

    [TestMethod]
    public void Color_ProvidesExpectedInterpolationHsvAndOperators()
    {
        Assert.AreEqual(new Color(0.5f, 0, 0.5f, 1), Color.Lerp(Color.Known.Red, Color.Known.Blue, 0.5f));
        Assert.AreEqual(Color.Known.Red, Color.FromHsv(0, 1, 1));
        Assert.AreEqual(new Color(0.5f, 0, 0, 0.5f), Color.Known.Red * new Color(0.5f, 0.5f, 0.5f, 0.5f));
        Assert.AreEqual(new Color(0.5f, 0, 0, 0.5f), Color.Known.Red * 0.5f);
    }

    [TestMethod]
    public void Color_ConvertsSrgbInRgbChannelsAndProvidesLinearKnownColors()
    {
        Color srgb = new(0.5f, 0, 1, 0.25f);
        Color linear = srgb.SrgbToLinear();
        Assert.AreEqual(Color.DecodeSrgb(0.5f), linear.R);
        Assert.AreEqual(0f, linear.G);
        Assert.AreEqual(1f, linear.B);
        Assert.AreEqual(0.25f, linear.A);
        Assert.AreEqual(srgb, linear.LinearToSrgb());
        Assert.AreEqual(Color.FromSrgb(0xFF0000FF), Color.KnownLinear.Red);
        Assert.AreEqual(Color.Known.Red, Color.FromSrgb(255, 0, 0));
        Assert.AreEqual(0.5, Color.EncodeSrgb(Color.DecodeSrgb(0.5)));
        Color expectedCoral = Color.Known.Coral.SrgbToLinear();
        Assert.AreEqual(expectedCoral.R, Color.KnownLinear.Coral.R, 0.0000001f);
        Assert.AreEqual(expectedCoral.G, Color.KnownLinear.Coral.G, 0.0000001f);
        Assert.AreEqual(expectedCoral.B, Color.KnownLinear.Coral.B, 0.0000001f);
    }

    [TestMethod]
    [DoNotParallelize]
    public void Color_StringFormattingAndParsing_AreCultureIndependent()
    {
        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            Color color = new(0.25f, 0.5f, 0.75f, 1);

            Assert.AreEqual("(0.25, 0.50, 0.75, 1.00)", color.ToString());
            Assert.AreEqual("4080BFFF", color.ToHexString());
            Assert.AreEqual(Color.FromRgba(0xFF80FFFF), Color.FromHtml("#ff80ffff"));
            Assert.ThrowsExactly<FormatException>(() => Color.FromHtml("#xyz"));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }
}
