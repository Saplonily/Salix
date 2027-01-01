using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Salix.Tests.AssetPipeline;

[TestClass]
public sealed class AssetProjectTests
{
    private string _root = null!;
    private string Assets => Path.Combine(_root, "Assets");
    private string Project => Path.Combine(Assets, "assets.salix.json");
    private string Content => Path.Combine(_root, "Content");

    [TestInitialize]
    public void CreateProject()
    {
        _root = Directory.CreateTempSubdirectory("Salix project ").FullName;
        Directory.CreateDirectory(Assets);
    }

    [TestCleanup]
    public void DeleteProject() => Directory.Delete(_root, true);

    [TestMethod]
    public void ImportsAndPerFileTrackAdditionsRenamesAndRemovalsWithoutRecookingOtherResources()
    {
        File.WriteAllText(Project, """
            { "version": 1, "imports": ["**/assets.salix.json", "Maps/./assets.salix.json", "Optional/*.json"] }
            """);
        string maps = Directory.CreateDirectory(Path.Combine(Assets, "Maps")).FullName;
        string cave = Directory.CreateDirectory(Path.Combine(maps, "cave")).FullName;
        File.WriteAllText(Path.Combine(maps, "assets.salix.json"), """
            { "version": 1, "resources": [
              { "type": "raw", "perFile": { "root": ".", "include": ["**/*.json"],
                "exclude": ["assets.salix.json", "**/draft.json"], "key": "maps/{path}" } }
            ] }
            """);
        File.WriteAllText(Path.Combine(maps, "draft.json"), "draft");
        File.WriteAllText(Path.Combine(maps, "forest.json"), "forest");
        File.WriteAllText(Path.Combine(cave, "a.json"), "a");
        Run(true);
        string forest = Path.Combine(Content, "maps", "forest");
        string first = Path.Combine(Content, "maps", "cave", "a");
        Assert.AreEqual("forest", File.ReadAllText(forest));
        Assert.AreEqual("a", File.ReadAllText(first));
        Assert.HasCount(2, Directory.GetFiles(Content, "*", SearchOption.AllDirectories));

        File.SetLastWriteTimeUtc(forest, DateTime.UnixEpoch);
        File.Move(Path.Combine(cave, "a.json"), Path.Combine(cave, "b.json"));
        string extra = Directory.CreateDirectory(Path.Combine(Assets, "More")).FullName;
        File.WriteAllText(Path.Combine(extra, "assets.salix.json"), """
            { "version": 1, "resources": [{ "key": "extra", "type": "raw", "source": "../Maps/forest.json" }] }
            """);
        Run(true);
        Assert.IsFalse(File.Exists(first));
        Assert.AreEqual("a", File.ReadAllText(Path.Combine(Content, "maps", "cave", "b")));
        Assert.AreEqual("forest", File.ReadAllText(Path.Combine(Content, "extra")));
        Assert.AreEqual(DateTime.UnixEpoch, File.GetLastWriteTimeUtc(forest));

        Directory.Delete(extra, true);
        File.Delete(Path.Combine(cave, "b.json"));
        File.WriteAllText(Path.Combine(Content, "user.txt"), "keep");
        File.WriteAllText(Path.Combine(maps, "forest.json"), "autumn");
        File.SetLastWriteTimeUtc(Path.Combine(maps, "forest.json"), DateTime.UnixEpoch);
        Run(true);
        Assert.AreEqual("autumn", File.ReadAllText(forest));
        Assert.AreEqual("keep", File.ReadAllText(Path.Combine(Content, "user.txt")));
        Assert.HasCount(2, Directory.GetFiles(Content, "*", SearchOption.AllDirectories));
    }

    [TestMethod]
    public void OutputListTracksOnlyDeclaredDeliverablesAcrossCacheHitsAndRemovals()
    {
        File.WriteAllText(Project, """
            { "version": 1, "resources": [
              { "type": "raw", "perFile": { "root": ".", "include": "*.txt", "key": "notes/{file}" } }
            ] }
            """);
        string input = Path.Combine(Assets, "hello world.txt");
        File.WriteAllText(input, "hello");
        string list = Path.Combine(_root, "outputs.txt");
        Run(true, "--output-list", list);
        File.WriteAllText(Path.Combine(Content, "unrelated.txt"), "keep");
        File.Delete(list);
        Run(true, "--output-list", list);
        CollectionAssert.AreEqual(new[] { "notes/hello world.txt" }, File.ReadAllLines(list));
        File.Delete(input);
        Run(true, "--output-list", list);
        Assert.IsEmpty(File.ReadAllLines(list));
    }

    [TestMethod]
    public void AudioClipPreservesSourceBytesAndRebuildsWhenOnlyLoadModeChanges()
    {
        byte[] source = new byte[131_073];
        source[0] = 0x80;
        source[^1] = 0xff;
        File.WriteAllBytes(Path.Combine(Assets, "click.WAV"), source);
        File.WriteAllText(Project, """
            { "version": 1, "resources": [
              { "type": "audioClip", "key": "ui/click", "source": "click.WAV" }
            ] }
            """);
        Run(true);
        string clip = Path.Combine(Content, "ui", "click.audio");
        byte[] expected = [.. "SLAU"u8, 1, 0, 1, 0, .. source];
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(clip));

        File.WriteAllText(Project, """
            { "version": 1, "resources": [
              { "type": "audioClip", "key": "ui/click", "source": "click.WAV", "loadMode": "streaming" }
            ] }
            """);
        Run(true);
        expected[5] = 2;
        CollectionAssert.AreEqual(expected, File.ReadAllBytes(clip));
    }

    [TestMethod]
    public void AudioClipPerFileTracksEachCodecUnderItsExtensionlessRelativePath()
    {
        string sounds = Directory.CreateDirectory(Path.Combine(Assets, "Sounds")).FullName;
        string room = Directory.CreateDirectory(Path.Combine(sounds, "room")).FullName;
        string door = Path.Combine(room, "door.open.flac");
        File.WriteAllBytes(door, [0, 7]);
        File.WriteAllBytes(Path.Combine(sounds, "bell.mp3"), [3, 0xff, 0]);
        File.WriteAllText(Project, """
            { "version": 1, "resources": [
              { "type": "audioClip", "loadMode": "compressed",
                "perFile": { "root": "Sounds", "include": ["**/*.mp3", "**/*.flac"], "key": "sfx/{path}" } }
            ] }
            """);
        string list = Path.Combine(_root, "outputs.txt");
        Run(true, "--output-list", list);
        CollectionAssert.AreEqual(new[] { "sfx/bell.audio", "sfx/room/door.open.audio" }, File.ReadAllLines(list));
        string bellClip = Path.Combine(Content, "sfx", "bell.audio");
        string doorClip = Path.Combine(Content, "sfx", "room", "door.open.audio");
        byte[] bellBytes = [.. "SLAU"u8, 1, 1, 2, 0, 3, 0xff, 0];
        byte[] doorBytes = [.. "SLAU"u8, 1, 1, 3, 0, 0, 7];
        CollectionAssert.AreEqual(bellBytes, File.ReadAllBytes(bellClip));
        CollectionAssert.AreEqual(doorBytes, File.ReadAllBytes(doorClip));

        File.SetLastWriteTimeUtc(bellClip, DateTime.UnixEpoch);
        File.Delete(door);
        Run(true, "--output-list", list);
        Assert.IsFalse(File.Exists(doorClip));
        Assert.AreEqual(DateTime.UnixEpoch, File.GetLastWriteTimeUtc(bellClip));
        CollectionAssert.AreEqual(new[] { "sfx/bell.audio" }, File.ReadAllLines(list));
    }

    [TestMethod]
    public void AtlasAvoidsWastingAFullHeightRowOnShortSprites()
    {
        File.WriteAllText(Project, """
            { "version": 1, "resources": [{ "type": "spriteSet", "key": "mixed", "source": "*.png" }] }
            """);
        foreach (int height in new[] { 2, 18 })
        {
            using FileStream stream = File.Create(Path.Combine(Assets, $"{height}.png"));
            new StbImageWriteSharp.ImageWriter().WritePng(new byte[2 * height * 4], 2, height,
                StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, stream);
        }
        Run(true);
        using FileStream image = File.OpenRead(Path.Combine(Content, "mixed.png"));
        var atlas = StbImageSharp.ImageResult.FromStream(image);
        Assert.AreEqual(4 * 20 + 4 * 4, atlas.Width * atlas.Height);
    }

    [TestMethod]
    public void ProfileSwitchReplacesSpriteOutputsButKeepsExplicitAtlasAndRepairsMissingParts()
    {
        string icons = Directory.CreateDirectory(Path.Combine(Assets, "Art", "Icons")).FullName;
        File.Copy(Path.Combine(AppContext.BaseDirectory, "corners.png"), Path.Combine(icons, "icon.png"));
        File.WriteAllText(Project, """
            { "version": 1, "profiles": { "dev": { "sprites": { "packing": "none" } } }, "resources": [
              { "type": "spriteSet", "key": "ui", "source": "Art/**/*.png", "aliases": { "item": "Icons/icon" } },
              { "type": "textureAtlas", "key": "terrain", "regions": { "tile": "Art/Icons/icon.png" } }
            ] }
            """);
        Run(true, "--profile", "dev");
        string loose = Path.Combine(Content, "ui", "Icons", "icon.png");
        string descriptor = Path.Combine(Content, "ui.sprites");
        Assert.IsTrue(File.Exists(loose));
        Assert.IsFalse(File.Exists(Path.Combine(Content, "ui", "item.png")));
        CollectionAssert.AreEqual(new[] { "# salix-sprites v1", "packing none", "sprite Icons/icon", "alias item Icons/icon" },
            File.ReadAllLines(descriptor));
        string terrain = Path.Combine(Content, "terrain.txt");
        StringAssert.Contains(File.ReadAllText(terrain), "tile ");
        File.Delete(terrain);
        Run(true);
        Assert.IsFalse(File.Exists(loose));
        Assert.IsTrue(File.Exists(terrain));
        Assert.IsFalse(File.Exists(Path.Combine(Content, "ui.txt")));
        string[] table = File.ReadAllLines(descriptor);
        Assert.AreEqual("packing atlas", table[1]);
        StringAssert.StartsWith(table[2], "sprite Icons/icon 1 1 ");
        Assert.AreEqual("alias item Icons/icon", table[3]);
        Run(true, "--profile", "dev");
        Assert.IsTrue(File.Exists(loose));
        Assert.IsFalse(File.Exists(Path.Combine(Content, "ui.png")));
    }

    [TestMethod]
    public void FontVariantsInheritAndReplaceRangesAndBadCookDoesNotPublishPartialChanges()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "SalixSampleSans.ttf"), Path.Combine(Assets, "font.ttf"));
        File.WriteAllText(Project, """
            { "version": 1, "resources": [
              { "type": "raw", "key": "readme", "source": "note" },
              { "type": "bitmapFont", "source": "font.ttf", "ranges": ["U+0020", "U+0041"], "variants": {
                "fonts/body": { "pixelSize": 16 }, "fonts/score": { "pixelSize": 32, "ranges": ["U+0030"] }
              } }
            ] }
            """);
        File.WriteAllText(Path.Combine(Assets, "note"), "original");
        Run(true);
        string[] body = File.ReadAllLines(Path.Combine(Content, "fonts", "body.font"));
        Assert.IsFalse(File.Exists(Path.Combine(Content, "fonts", "body.txt")));
        Assert.HasCount(4, body.Single(line => line.StartsWith("U+0020 ")).Split(' '));
        Assert.HasCount(8, body.Single(line => line.StartsWith("U+0041 ")).Split(' '));
        string score = File.ReadAllText(Path.Combine(Content, "fonts", "score.font"));
        StringAssert.Contains(score, "U+0030");
        Assert.IsFalse(score.Contains("U+0041"));
        File.WriteAllText(Path.Combine(Assets, "note"), "changed");
        File.WriteAllText(Path.Combine(Assets, "font.ttf"), "bad font");
        Run(false);
        Assert.AreEqual("original", File.ReadAllText(Path.Combine(Content, "readme")));
    }

    [TestMethod]
    public void FontPerFileUnionsRangesAndTextAndTracksFilesRelativeToImportedManifest()
    {
        File.WriteAllText(Project, """{"version":1,"imports":["ui/fonts.json"]}""");
        string ui = Directory.CreateDirectory(Path.Combine(Assets, "ui")).FullName;
        string faces = Directory.CreateDirectory(Path.Combine(ui, "faces")).FullName;
        File.Copy(Path.Combine(AppContext.BaseDirectory, "SalixSampleSans.ttf"), Path.Combine(faces, "body.ttf"));
        File.WriteAllText(Path.Combine(ui, "fonts.json"), """
            { "version": 1, "resources": [{ "type": "bitmapFont", "pixelSize": 32,
              "perFile": { "root": "faces", "include": "*.ttf", "key": "ui/{name}" },
              "ranges": ["U+0041-U+0042"], "characters": "B你\r\n\uD83D\uDE00",
              "characterFiles": ["common.txt", "labels.txt"] }] }
            """);
        File.WriteAllText(Path.Combine(ui, "common.txt"), " A\r\n好\n\U0001F600\U0001F601", Encoding.UTF8);
        string labels = Path.Combine(ui, "labels.txt");
        File.WriteAllText(labels, "V");
        string warning = Run(true);
        Assert.HasCount(1, warning.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        StringAssert.Contains(warning, "ui/body");
        StringAssert.Contains(warning, "2 missing glyph");
        StringAssert.Contains(warning, "U+1F600, U+1F601");

        string output = Path.Combine(Content, "ui", "body.font");
        string[] rows = File.ReadAllLines(output);
        Assert.AreEqual("# salix-font v3", rows[0]);
        CollectionAssert.AreEqual(new[] { "U+0020", "U+0041", "U+0042", "U+0056", "U+4F60", "U+597D" },
            rows.Skip(2).Select(row => row.Split(' ')[0]).ToArray());
        File.SetLastWriteTimeUtc(output, DateTime.UnixEpoch);
        Run(true);
        Assert.AreEqual(DateTime.UnixEpoch, File.GetLastWriteTimeUtc(output));

        File.WriteAllText(labels, "X");
        File.SetLastWriteTimeUtc(labels, DateTime.UnixEpoch);
        Run(true);
        string updated = File.ReadAllText(output);
        StringAssert.Contains(updated, "U+0058 ");
        Assert.IsFalse(updated.Contains("U+0056 "));
    }

    [TestMethod]
    public void FontCharacterFileRequiresUtf8AndPreservesSpacesWithoutOutlines()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "SalixSampleSans.ttf"), Path.Combine(Assets, "font.ttf"));
        File.WriteAllText(Project, """
            { "version": 1, "resources": [{ "type": "bitmapFont", "key": "ui", "source": "font.ttf",
              "pixelSize": 24, "characterFiles": ["text.txt"] }] }
            """);
        string path = Path.Combine(Assets, "text.txt");
        File.WriteAllText(path, " ", Encoding.Unicode);
        StringAssert.Contains(Run(false), "UTF-8");
        File.WriteAllText(path, "\r\n", Encoding.UTF8);
        StringAssert.Contains(Run(false), "at least one Unicode scalar");
        File.WriteAllText(path, " \r\n ", Encoding.UTF8);
        Run(true);
        string[] rows = File.ReadAllLines(Path.Combine(Content, "ui.font"));
        Assert.HasCount(3, rows);
        Assert.IsTrue(Field(rows, "U+0020", 1) > 0);
        Assert.HasCount(4, rows[2].Split(' '));
    }

    [TestMethod]
    public void FontSourcesUseFirstAvailableGlyphAndCombineScaledShiftedMetricsAndSameSourceKerning()
    {
        string full = Path.Combine(Assets, "full.ttf");
        string limited = Path.Combine(Assets, "limited.ttf");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "SalixSampleSans.ttf"), full);
        File.WriteAllBytes(limited, LimitAsciiToA(File.ReadAllBytes(full)));
        const string first = """{ "source": "limited.ttf", "baselineOffset": -1.25 }""";
        const string second = """{ "source": "full.ttf", "scale": 0.5, "baselineOffset": 8.5 }""";
        string[] Bake(string sources)
        {
            File.WriteAllText(Project, $$"""
                { "version": 1, "resources": [{ "type": "bitmapFont", "pixelSize": 32,
                  "sources": [{ "source": "full.ttf" }], "characters": "AVTo", "kerning": true,
                  "variants": { "normal": {}, "small": { "pixelSize": 16 }, "mixed": { "sources": [{{sources}}] } } }] }
                """);
            Run(true);
            return File.ReadAllLines(Path.Combine(Content, "mixed.font"));
        }

        string[] reversed = Bake($"{second}, {first}");
        string[] normal = File.ReadAllLines(Path.Combine(Content, "normal.font"));
        string[] small = File.ReadAllLines(Path.Combine(Content, "small.font"));
        Assert.AreEqual(Field(small, "U+0041", 1), Field(reversed, "U+0041", 1));
        Assert.IsTrue(Field(reversed, "kern U+0041 U+0056", 3) < 0);

        string[] mixed = Bake($"{first}, {second}");
        float baseline = Field(normal, "metrics", 1) + 1.25f;
        float below = Field(small, "metrics", 2) - Field(small, "metrics", 1) + 8.5f;
        Assert.AreEqual(baseline, Field(mixed, "metrics", 1), 0.0001f);
        Assert.AreEqual(baseline + below, Field(mixed, "metrics", 2), 0.0001f);
        Assert.AreEqual(Field(normal, "U+0041", 1), Field(mixed, "U+0041", 1));
        Assert.AreEqual(Field(normal, "U+0041", 3) - 1.25f, Field(mixed, "U+0041", 3));
        Assert.AreEqual(Field(small, "U+0056", 1), Field(mixed, "U+0056", 1));
        Assert.AreEqual(Field(small, "U+0056", 3) + 8.5f, Field(mixed, "U+0056", 3));
        Assert.AreEqual(Field(small, "U+0056", 7), Field(mixed, "U+0056", 7));
        Assert.IsFalse(mixed.Any(row => row.StartsWith("kern U+0041 U+0056 ")));
        Assert.AreEqual(Field(small, "kern U+0054 U+006F", 3), Field(mixed, "kern U+0054 U+006F", 3));

        File.Copy(limited, full, overwrite: true);
        Run(true);
        Assert.IsFalse(File.ReadAllText(Path.Combine(Content, "mixed.font")).Contains("U+0056"));
    }

    private static byte[] LimitAsciiToA(byte[] font)
    {
        // Both Unicode mappings in the bundled font share a format-4 subtable. Shorten only its first segment.
        int tableCount = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
        int record = Enumerable.Range(0, tableCount).Select(i => 12 + 16 * i)
            .Single(offset => font.AsSpan(offset, 4).SequenceEqual("cmap"u8));
        int cmap = BinaryPrimitives.ReadInt32BigEndian(font.AsSpan(record + 8));
        int subtable = cmap + BinaryPrimitives.ReadInt32BigEndian(font.AsSpan(cmap + 8));
        Assert.AreEqual((ushort)4, BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(subtable)));
        BinaryPrimitives.WriteUInt16BigEndian(font.AsSpan(subtable + 14), 'A');
        return font;
    }

    private static float Field(string[] rows, string prefix, int index)
        => float.Parse(rows.Single(row => row.StartsWith(prefix + " ", StringComparison.Ordinal)).Split(' ')[index], CultureInfo.InvariantCulture);

    [TestMethod]
    public void FontKerningIsOptInAndFollowsGlyphRowsAfterRebuild()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "SalixSampleSans.ttf"), Path.Combine(Assets, "font.ttf"));
        string[] Bake(string options)
        {
            File.WriteAllText(Project, $$"""
                { "version": 1, "resources": [{ "type": "bitmapFont", "key": "ui", "source": "font.ttf",
                  "pixelSize": 32, "characters": "AVx,"{{options}} }] }
                """);
            Run(true);
            return File.ReadAllLines(Path.Combine(Content, "ui.font"));
        }
        Assert.IsFalse(Bake("").Any(row => row.StartsWith("kern ")));
        string[] rows = Bake(", \"kerning\": true");
        Assert.IsTrue(Field(rows, "kern U+0041 U+0056", 3) < 0);
        Assert.IsTrue(Field(rows, "kern U+0078 U+002C", 3) > 0);
        Assert.IsTrue(rows.Skip(2).Take(4).All(row => row.StartsWith("U+")));
        Assert.IsTrue(rows.Skip(6).All(row => row.StartsWith("kern ") && !row.EndsWith(" 0")));
    }

    [TestMethod]
    public void ShaderProgramPublishesBothEntryPointsTogetherAndKeepsTheLastGoodPairOnFailure()
    {
        File.WriteAllText(Project, """
            { "version": 1, "resources": [
              { "type": "shaderProgram", "key": "scene",
                "vertex": { "source": "scene.hlsl", "entryPoint": "Vertex" },
                "fragment": { "source": "scene.hlsl", "entryPoint": "Pixel" } }
            ] }
            """);
        string source = Path.Combine(Assets, "scene.hlsl");
        const string vertex = "float4 Vertex(float4 p : POSITION) : SV_Position { return p; }";
        File.WriteAllText(source, vertex + "\nfloat4 Pixel() : SV_Target { return 1; }");
        Run(true);
        string path = Path.Combine(Content, "scene.shader");
        CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(Content));
        byte[] package = File.ReadAllBytes(path);
        using BinaryReader reader = new(new MemoryStream(package));
        ReadProgram(reader, "Vertex", "Pixel");

        File.WriteAllText(source, vertex);
        StringAssert.Contains(Run(false), "Pixel");
        CollectionAssert.AreEqual(package, File.ReadAllBytes(path));
    }

    [TestMethod]
    public void CanvasShaderBundlesReflectedOffsetsAndTextureNamesInSlotOrderWithoutThePrimary()
    {
        File.WriteAllText(Project, """
            { "version": 1, "resources": [
              { "type": "canvasShader", "key": "effects/mix", "fragment": { "source": "mix.hlsl" } }
            ] }
            """);
        File.WriteAllText(Path.Combine(Assets, "mix.hlsl"), """
            #include <Salix/Sprite.hlsli>
            cbuffer Material : register(b0) { float weight; float2 shift; int mode; float4 glow; float3 tint; };
            Texture2D Light : register(t2);
            SamplerState LightSampler : register(s2);
            Texture2D Mask : register(t1);
            SamplerState MaskSampler : register(s1);
            float4 main(SpriteInput input) : SV_Target
            {
                float4 light = Light.Sample(LightSampler, input.TexCoord + shift);
                float4 mask = Mask.Sample(MaskSampler, input.TexCoord);
                return SampleSprite(input) * mask * weight + light * glow * float4(tint, mode);
            }
            """);
        Run(true);
        using BinaryReader reader = new(File.OpenRead(Path.Combine(Content, "effects", "mix.canvasshader")));
        CollectionAssert.AreEqual("S2D2"u8.ToArray(), reader.ReadBytes(4));
        Assert.AreEqual(64, reader.ReadInt32());
        Assert.AreEqual(5, reader.ReadInt32());
        Assert.AreEqual(("weight", "float", 0), ReadField());
        Assert.AreEqual(("shift", "float2", 8), ReadField());
        Assert.AreEqual(("mode", "int", 16), ReadField());
        Assert.AreEqual(("glow", "float4", 32), ReadField());
        Assert.AreEqual(("tint", "float3", 48), ReadField());
        Assert.AreEqual(2, reader.ReadInt32());
        Assert.AreEqual("Mask", reader.ReadString());
        Assert.AreEqual("Light", reader.ReadString());
        ReadProgram(reader, "main", "main");

        (string, string, int) ReadField() => (reader.ReadString(), reader.ReadString(), reader.ReadInt32());
    }

    [TestMethod]
    public void CanvasShaderTracksBothStagesIncludesAsOneOutputAndAllowsUnusedInputsAndPrimary()
    {
        File.WriteAllText(Project, """
            { "version": 1, "resources": [
              { "type": "canvasShader", "vertex": { "source": "v.hlsl", "entryPoint": "Vertex" },
                "variants": { "effect": { "fragment": { "source": "f.hlsl", "entryPoint": "Pixel" } } } }
            ] }
            """);
        File.WriteAllText(Path.Combine(Assets, "v.hlsl"), """
            #include <Salix/Sprite.hlsli>
            #include "vertex scale.hlsli"
            SpriteInput Vertex(float2 p : POSITION, float2 uv : TEXCOORD0, float4 color : COLOR0)
            {
                SpriteInput output = { float4(p * SCALE, 0, 1), float2(0, 0), color };
                return output;
            }
            """);
        File.WriteAllText(Path.Combine(Assets, "f.hlsl"), """
            #include <Salix/Sprite.hlsli>
            #include "pixel scale.hlsli"
            Texture2D Mask : register(t1);
            SamplerState MaskSampler : register(s1);
            float4 Pixel(SpriteInput input) : SV_Target
            {
                return Mask.Sample(MaskSampler, input.Position.xy * SCALE) * input.Color;
            }
            """);
        string vertex = Path.Combine(Assets, "vertex scale.hlsli");
        string fragment = Path.Combine(Assets, "pixel scale.hlsli");
        string output = Path.Combine(Content, "effect.canvasshader");
        string list = Path.Combine(_root, "outputs.txt");
        File.WriteAllText(vertex, "#define SCALE 0.5");
        File.WriteAllText(fragment, "#define SCALE 0.25");
        Run(true, "--output-list", list);
        CollectionAssert.AreEqual(new[] { "effect.canvasshader" }, File.ReadAllLines(list));
        CollectionAssert.AreEqual(new[] { output }, Directory.GetFiles(Content));
        var original = ReadStages();
        File.SetLastWriteTimeUtc(output, DateTime.UnixEpoch);
        Run(true);
        Assert.AreEqual(DateTime.UnixEpoch, File.GetLastWriteTimeUtc(output));

        File.WriteAllText(vertex, "#define SCALE 0.75");
        Run(true);
        CollectionAssert.AreNotEqual(original.Vertex, ReadStages().Vertex);
        File.WriteAllText(fragment, "#define SCALE 0.125");
        Run(true);
        CollectionAssert.AreNotEqual(original.Fragment, ReadStages().Fragment);

        (byte[] Vertex, byte[] Fragment) ReadStages()
        {
            using BinaryReader reader = new(File.OpenRead(output));
            CollectionAssert.AreEqual("S2D2"u8.ToArray(), reader.ReadBytes(4));
            Assert.AreEqual(0, reader.ReadInt32());
            Assert.AreEqual(0, reader.ReadInt32());
            Assert.AreEqual(1, reader.ReadInt32());
            Assert.AreEqual("Mask", reader.ReadString());
            return ReadProgram(reader, "Vertex", "Pixel");
        }
    }

    private static (byte[] Vertex, byte[] Fragment) ReadProgram(BinaryReader reader, string vertex, string fragment)
    {
        CollectionAssert.AreEqual("SSP1"u8.ToArray(), reader.ReadBytes(4));
        var stages = (ReadStage(reader, vertex), ReadStage(reader, fragment));
        Assert.AreEqual(reader.BaseStream.Length, reader.BaseStream.Position);
        return stages;
    }

    private static byte[] ReadStage(BinaryReader reader, string entry)
    {
        Assert.AreEqual(entry, Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32())));
        int length = reader.ReadInt32();
        byte[] bytes = reader.ReadBytes(length);
        Assert.HasCount(length, bytes);
        Assert.AreEqual(0x07230203, System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes));
        return bytes;
    }

    [TestMethod]
    public void ExplicitSelfImportIsAnErrorAndCyclesShowTheChain()
    {
        File.WriteAllText(Project, """{"version":1,"imports":["other.json"]}""");
        File.WriteAllText(Path.Combine(Assets, "other.json"), """{"version":1,"imports":["assets.salix.json"]}""");
        string error = Run(false);
        StringAssert.Contains(error, "Import cycle");
        StringAssert.Contains(error, "other.json");
        File.WriteAllText(Project, """{"version":1,"imports":["./assets.salix.json"]}""");
        StringAssert.Contains(Run(false), "Import cycle");
    }

    [TestMethod]
    [DataRow("""{"type":"raw","key":"x","variants":{"y":{}},"source":"in"}""", "exactly one")]
    [DataRow("""{"type":"raw","key":"../out","source":"in"}""", "Invalid resource path")]
    [DataRow("""{"type":"raw","key":"x","source":"in"},{"type":"raw","variants":{"x":{"source":"in"}}}""", "Duplicate resource key")]
    [DataRow("""{"type":"texture2D","key":"x","source":"in"},{"type":"raw","key":"x.png","source":"in"}""", "Multiple resources")]
    [DataRow("""{"type":"raw","key":"x","source":"in","sources":[]}""", "Unexpected property")]
    [DataRow("""{"type":"audioClip","key":"x","source":"in"}""", "Unsupported audio file extension")]
    [DataRow("""{"type":"audioClip","perFile":{"root":".","include":"*.json","key":"{path}"}}""", "Unsupported audio file extension")]
    [DataRow("""{"type":"audioClip","loadMode":"lazy","perFile":{"root":"missing","include":"*.wav","key":"{path}"}}""", "loadMode")]
    [DataRow("""{"type":"shader","key":"x","stage":"Vertex","source":"in"}""", "Unknown resource type")]
    [DataRow("""{"type":"shaderProgram","key":"x","fragment":{"source":"in"}}""", "vertex")]
    [DataRow("""{"type":"canvasShader","key":"x"}""", "fragment")]
    [DataRow("""{"type":"canvasShader","variants":{"x":{"vertex":{"source":"in"}}}}""", "fragment")]
    [DataRow("""{"type":"canvasShader","key":"x","fragment":{"source":"in","stage":"Fragment"}}""", "Unexpected property")]
    [DataRow("""{"type":"raw","perFile":{"root":"missing","include":"*.json","key":"{unknown}"}}""", "Invalid perFile key")]
    [DataRow("""{"type":"bitmapFont","perFile":{"root":"missing","include":"*.ttf","key":"{name}"}}""", "pixelSize")]
    [DataRow("""{"type":"bitmapFont","perFile":{"root":".","include":"*.ttf","key":"{name}"},"sources":[{"source":"in"}],"characters":"A","pixelSize":16}""", "perFile")]
    [DataRow("""{"type":"bitmapFont","key":"x","source":"in","sources":[{"source":"in"}],"characters":"A","pixelSize":16}""", "sources")]
    [DataRow("""{"type":"bitmapFont","key":"x","sources":[],"characters":"A","pixelSize":16}""", "sources")]
    [DataRow("""{"type":"bitmapFont","key":"x","sources":[{"source":"in","scale":0}],"characters":"A","pixelSize":16}""", "scale")]
    [DataRow("""{"type":"bitmapFont","key":"x","sources":[{"source":"in","scale":1e99}],"characters":"A","pixelSize":16}""", "scale")]
    [DataRow("""{"type":"bitmapFont","key":"x","sources":[{"source":"in","baselineOffset":-1e99}],"characters":"A","pixelSize":16}""", "baselineOffset")]
    [DataRow("""{"type":"bitmapFont","key":"x","source":"in","characterFiles":["missing.txt"],"pixelSize":16}""", "missing.txt")]
    [DataRow("""{"type":"bitmapFont","key":"x","source":"in","ranges":["U+4000-U+7FFC"],"characters":"A","characterFiles":["in"],"pixelSize":16}""", "16384")]
    public void InvalidDeclarationsFailBeforePublishing(string resources, string message)
    {
        File.WriteAllText(Project, "{\"version\":1,\"resources\":[" + resources + "]}");
        File.WriteAllText(Path.Combine(Assets, "in"), "data");
        StringAssert.Contains(Run(false), message);
        Assert.IsFalse(Directory.Exists(Content));
    }

    [TestMethod]
    [DataRow("float3 main() : SV_Target { return 1; }", "StageOutput")]
    [DataRow("float4 main(float3 uv : TEXCOORD0) : SV_Target { return uv.x; }", "StageInput")]
    [DataRow("float4 main(centroid float2 uv : TEXCOORD0) : SV_Target { return uv.x; }", "interpolation")]
    [DataRow("cbuffer P : register(b1) { float x; }; float4 main() : SV_Target { return x; }", "b0")]
    [DataRow("cbuffer P : register(b0, space1) { float x; }; float4 main() : SV_Target { return x; }", "space0")]
    [DataRow("cbuffer P : register(b0) { float x : packoffset(c1024); }; float4 main() : SV_Target { return x; }", "16 KiB")]
    [DataRow("cbuffer P : register(b0) { float x[2]; }; float4 main() : SV_Target { return x[1]; }", "parameter 'x'")]
    [DataRow("cbuffer P : register(b0) { float2x2 x; }; float4 main() : SV_Target { return x[0][0]; }", "parameter 'x'")]
    [DataRow("StructuredBuffer<float4> x : register(t1); float4 main() : SV_Target { return x[0]; }", "StorageBuffer")]
    [DataRow("Texture2D x : register(t2); SamplerState s : register(s2); float4 main() : SV_Target { return x.Sample(s, 0); }", "t1/s1")]
    [DataRow("TextureCube x : register(t1); SamplerState s : register(s1); float4 main() : SV_Target { return x.Sample(s, 1); }", "Texture2D")]
    [DataRow("Texture2D x[2] : register(t1); SamplerState s : register(s1); float4 main() : SV_Target { return x[0].Sample(s, 0); }", "non-array")]
    [DataRow("Texture2D<float> x : register(t1); SamplerComparisonState s : register(s1); float4 main() : SV_Target { return x.SampleCmp(s, 0, 1); }", "SamplerState")]
    [DataRow("Texture2D x : register(t1); SamplerState s : register(s1); float4 main(SpriteInput i) : SV_Target { return x.Sample(SpriteSampler, i.TexCoord) * SpriteTexture.Sample(s, i.TexCoord); }", "t1/s1")]
    public void CanvasShaderRejectsUnsupportedFragmentInterfacesAndResources(string shader, string message)
    {
        File.WriteAllText(Project, """
            { "version": 1, "resources": [{ "type": "canvasShader", "key": "bad", "fragment": { "source": "bad.hlsl" } }] }
            """);
        File.WriteAllText(Path.Combine(Assets, "bad.hlsl"), "#include <Salix/Sprite.hlsli>\n" + shader);
        StringAssert.Contains(Run(false), message);
        Assert.IsFalse(Directory.Exists(Content));
    }

    [TestMethod]
    [DataRow("float3 p : POSITION", "", "float4(p, 1)", "StageInput")]
    [DataRow("float2 p : POSITION", "cbuffer P : register(b0) { float scale; };", "float4(p * scale, 0, 1)", "UniformBuffer")]
    public void CanvasShaderRejectsIncompatibleCustomVertexShaders(string input, string resources, string position, string message)
    {
        File.WriteAllText(Project, """
            { "version": 1, "resources": [{ "type": "canvasShader", "key": "bad", "vertex": { "source": "bad.hlsl" },
              "fragment": { "source": "bad.hlsl", "entryPoint": "Pixel" } }] }
            """);
        File.WriteAllText(Path.Combine(Assets, "bad.hlsl"), $$"""
            #include <Salix/Sprite.hlsli>
            {{resources}}
            SpriteInput main({{input}}, float2 uv : TEXCOORD0, float4 color : COLOR0)
            {
                SpriteInput output = { {{position}}, uv, color };
                return output;
            }
            float4 Pixel(SpriteInput input) : SV_Target { return SampleSprite(input); }
            """);
        StringAssert.Contains(Run(false), message);
    }

    private string Run(bool success, params string[] arguments)
    {
        ProcessStartInfo command = new("dotnet")
        {
            WorkingDirectory = _root,
            UseShellExecute = false,
            RedirectStandardError = true,
            ArgumentList = { Path.Combine(AppContext.BaseDirectory, "Salix.AssetPipeline.dll"), "build" }
        };
        foreach (string argument in arguments)
        {
            command.ArgumentList.Add(argument);
        }
        using Process process = Process.Start(command)!;
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.AreEqual(success, process.ExitCode == 0, error);
        return error;
    }
}
