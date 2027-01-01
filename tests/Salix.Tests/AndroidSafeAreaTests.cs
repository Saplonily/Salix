using System.Drawing;
using Salix.Android;

namespace Salix.Tests;

[TestClass]
public sealed class AndroidSafeAreaTests
{
    [TestMethod]
    public void EmbeddedView_ExcludesOnlyTheOverlappingPartOfTheBars()
    {
        Rectangle safe = new(30, 60, 970, 1800);
        Assert.AreEqual(new Rectangle(10, 0, 900, 1760),
            AndroidSafeArea.ToSurface(safe, new Rectangle(20, 100, 910, 1800), 910, 1800));
        Assert.AreEqual(new Rectangle(0, 0, 900, 1700),
            AndroidSafeArea.ToSurface(safe, new Rectangle(50, 100, 900, 1700), 900, 1700));
        Assert.AreEqual(Rectangle.Empty,
            AndroidSafeArea.ToSurface(safe, new Rectangle(0, 0, 500, 60), 500, 60));
    }

    [TestMethod]
    public void ScaledSurface_RoundsAsymmetricInsetsInward()
    {
        Rectangle safe = Rectangle.FromLTRB(3, 7, 97, 199);
        Assert.AreEqual(Rectangle.FromLTRB(2, 4, 48, 99),
            AndroidSafeArea.ToSurface(safe, new Rectangle(0, 0, 100, 200), 50, 100));
    }
}
