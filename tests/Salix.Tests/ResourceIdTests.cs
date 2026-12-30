namespace Salix.Tests;

[TestClass]
public sealed class ResourceIdTests
{
    [TestMethod]
    public void Invalid_IsTheDefaultValueAndReportsNotValid()
    {
        Assert.AreEqual(default(ResourceId), ResourceId.Invalid);
        Assert.IsFalse(ResourceId.Invalid.IsValid);
        Assert.IsFalse(new ResourceId(0).IsValid);
    }

    [TestMethod]
    public void Values_CompareByRawValue()
    {
        Assert.AreEqual(new ResourceId(0x0001_0000_0000_0007), new ResourceId(0x0001_0000_0000_0007));
        Assert.AreNotEqual(new ResourceId(1), new ResourceId(2));
        Assert.IsTrue(new ResourceId(42).IsValid);
        Assert.AreEqual(new ResourceId(42).GetHashCode(), new ResourceId(42).GetHashCode());
    }

    [TestMethod]
    public void ToString_DistinguishesInvalidFromValidHandles()
    {
        Assert.AreEqual("ResourceId(Invalid)", ResourceId.Invalid.ToString());
        Assert.AreEqual("ResourceId(0x000000000000002A)", new ResourceId(42).ToString());
    }
}
