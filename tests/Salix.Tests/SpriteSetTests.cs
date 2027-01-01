using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Salix.IO;
using Salix.Rendering;
using Salix.Resource;

namespace Salix.Tests;

[TestClass]
public sealed class SpriteSetTests
{
    private static readonly byte[] Image = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAAEUlEQVR4nGP8////fwYGBgYAGfgD/g/eHX8AAAAASUVORK5CYII=");

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void LogicalNamesAndAliasesBorrowOneSetUntilUnload(bool packed)
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        MemoryBlobSource<string> blobs = new();
        string body = packed ? "packing atlas\nsprite actor/run 0 0 2 1\nsprite sky 0 0 1 1" : "packing none\nsprite actor/run\nsprite sky";
        blobs.Add("world.sprites", Encoding.UTF8.GetBytes($"# salix-sprites v1\n{body}\nalias hero actor/run"));
        if (packed)
        {
            blobs.Add("world.png", Image);
        }
        else
        {
            blobs.Add("world/actor/run.png", Image);
            blobs.Add("world/sky.png", Image);
        }

        using ContentManager<string> content = new(config => config.UseRendering2D(device, blobs));
        SpriteSet set = content.Load<SpriteSet>("world");
        Sprite hero = set["hero"];
        Assert.IsTrue(set.TryGet("actor/run", out Sprite? original));
        Assert.AreSame(original, hero);
        Assert.AreSame(hero, content.Load<SpriteSet>("world")["hero"]);
        Assert.AreEqual(new Vector2(2, 1), hero.Size);
        Assert.IsFalse(set.TryGet("Hero", out _));
        Assert.ThrowsExactly<KeyNotFoundException>(() => _ = set["missing"]);
        Assert.IsFalse(content.TryGetLoaded<Texture2D>(packed ? "world.png" : "world/sky.png", out _));

        using Renderer2D renderer = new(device);
        using (RenderFrame frame = renderer.BeginFrame(32, 32))
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            Canvas2D canvas = pass.CreateCanvas();
            canvas.Sprite(hero, Vector2.Zero);
            canvas.Sprite(set["sky"], Vector2.One, new Vector2(-2, 1), Color.White);
        }
        Assert.AreEqual(packed ? 1 : 2, backend.DrawListCalls.Count(call => call == "DrawIndexed"));
        int released = backend.FreedResources.Count;
        content.Unload("world");
        Assert.AreEqual(packed ? 1 : 2, backend.FreedResources.Count - released);
        Assert.AreNotSame(hero, content.Load<SpriteSet>("world")["hero"]);
        using RenderFrame next = renderer.BeginFrame(32, 32);
        using RenderPass drawing = next.BeginPass(next.Output, ClearColor.Transparent);
        Assert.ThrowsExactly<ObjectDisposedException>(() => drawing.CreateCanvas().Sprite(hero, Vector2.Zero));
    }

    [TestMethod]
    public void CustomBlobKeysDrawOnlyThePackedContentRectangle()
    {
        FakeRenderingDeviceBackend backend = new();
        RenderingDevice device = new(backend);
        MemoryBlobSource<(int, SpriteSetPart, string?)> blobs = new();
        blobs.Add((7, SpriteSetPart.Metadata, null), "# salix-sprites v1\npacking atlas\nsprite tile 1 0 1 1"u8.ToArray());
        blobs.Add((7, SpriteSetPart.Atlas, null), Image);
        using SpriteSet sprites = new SpriteSetLoader(device).Load(7, blobs);
        using Renderer2D renderer = new(device);
        using (RenderFrame frame = renderer.BeginFrame(32, 32))
        using (RenderPass pass = frame.BeginPass(frame.Output, ClearColor.Transparent))
        {
            pass.CreateCanvas().Sprite(sprites["tile"], Vector2.Zero);
        }
        var vertices = MemoryMarshal.Cast<byte, VertexPositionTextureColor>(backend.LastBufferUpdate!.Value.Data.AsSpan());
        Assert.AreEqual(new Vector2(0.5f, 0), vertices[0].TextureCoordinate);
        Assert.AreEqual(Vector2.One, vertices[2].TextureCoordinate);
        Assert.AreEqual(new Vector2(-0.9375f, 0.9375f), vertices[2].Position);
    }

    [TestMethod]
    [DataRow("packing atlas\nsprite tile 1 0 2 1")]
    [DataRow("packing none\nsprite tile\nalias another tile\nalias chained another")]
    [DataRow("packing none\nsprite tile\nsprite tile")]
    public void InvalidSetReleasesPrivateTexturesAndCanRetry(string body)
    {
        FakeRenderingDeviceBackend backend = new();
        MemoryBlobSource<string> blobs = new();
        blobs.Add("ui.sprites", Encoding.UTF8.GetBytes("# salix-sprites v1\n" + body));
        blobs.Add("ui.png", Image);
        blobs.Add("ui/tile.png", Image);
        using ContentManager<string> content = new(config => config.UseSpriteSets(new RenderingDevice(backend), blobs));
        Assert.ThrowsExactly<InvalidDataException>(() => content.Load<SpriteSet>("ui"));
        Assert.HasCount(1, backend.FreedResources);
        blobs.Add("ui.sprites", "# salix-sprites v1\npacking none\nsprite tile"u8.ToArray());
        Assert.IsTrue(content.Load<SpriteSet>("ui").Contains("tile"));
    }
}
