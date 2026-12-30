using System.Text.Json.Nodes;
using StbImageSharp;

namespace Salix.AssetPipeline;

internal static class AssetCompiler
{
    internal static string[] Fields(string type) => type switch
    {
        "raw" or "texture2D" => ["source"],
        "audioClip" => ["source", "loadMode"],
        "spriteSet" => ["source", "aliases"],
        "textureAtlas" => ["source", "regions"],
        "bitmapFont" => ["source", "sources", "pixelSize", "ranges", "characters", "characterFiles", "kerning"],
        "shader" => ["source", "stage", "entryPoint"],
        "shaderProgram" or "shader2D" => ["vertex", "fragment"],
        _ => throw new InvalidDataException(SR.ResourceTypeUnknown(type))
    };

    internal static void Plan(AssetBuild build, string directory, string type, string key, JsonObject config, string packing)
    {
        switch (type)
        {
            case "spriteSet":
            case "textureAtlas":
                PlanImages(build, directory, key, config, type == "spriteSet" ? packing : null);
                break;
            case "shader2D":
                Shader2DBuilder.Plan(build, key, config.ContainsKey("vertex") ? ReadStage("vertex") : null, ReadStage("fragment"));
                break;
            case "shaderProgram":
                var vertex = ReadStage("vertex");
                var fragment = ReadStage("fragment");
                PlanShader(build, key + "_vs", vertex.Source, "Vertex", vertex.Entry);
                PlanShader(build, key + "_ps", fragment.Source, "Fragment", fragment.Entry);
                break;
            case "bitmapFont" when config.ContainsKey("sources"):
                if (config.ContainsKey("source") || config["sources"] is not JsonArray sources || sources.Count == 0)
                {
                    throw new InvalidDataException(SR.FontSourceInvalid);
                }
                var planFont = PlanFont(build, directory, config);
                planFont(key, sources.Select(item => FontSource.Read(directory, item)).ToArray());
                break;
            default:
                Action<string, string> plan = SingleFile(build, directory, type, config);
                plan(key, AssetFiles.Resolve(directory, config.Text("source")));
                break;
        }

        (string Source, string Entry) ReadStage(string name)
        {
            JsonObject stage = config.Required(name).AsObject();
            stage.AllowOnly("source", "entryPoint");
            return (AssetFiles.Resolve(directory, stage.Text("source")), stage.Text("entryPoint", "main"));
        }
    }

    internal static Action<string, string> SingleFile(AssetBuild build, string directory, string type, JsonObject config)
    {
        switch (type)
        {
            case "audioClip":
                return PlanAudioClip(build, config);
            case "bitmapFont":
                var planFont = PlanFont(build, directory, config);
                return (key, path) => planFont(key, [new FontSource(path)]);
            case "shader":
                string stage = config.Text("stage");
                string entry = config.Text("entryPoint", "main");
                if (stage is not ("Vertex" or "Fragment"))
                {
                    throw new InvalidDataException(SR.ShaderStageUnknown(stage));
                }
                return (key, path) => PlanShader(build, key, path, stage, entry);
            case "texture2D":
                return (key, path) => build.Copy(key + ".png", path);
            case "raw":
                return build.Copy;
            default:
                throw new InvalidDataException(SR.ResourceTypePerFileUnsupported(type));
        }
    }

    private static Action<string, string> PlanAudioClip(AssetBuild build, JsonObject config)
    {
        byte mode = config.Text("loadMode", "decoded") switch
        {
            "decoded" => 0,
            "compressed" => 1,
            "streaming" => 2,
            var value => throw new InvalidDataException(SR.AudioLoadModeUnknown(value))
        };
        return (key, path) =>
        {
            byte codec = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".wav" => 1,
                ".mp3" => 2,
                ".flac" => 3,
                _ => throw new InvalidDataException(SR.AudioExtensionUnsupported(path))
            };
            build.Copy(key + ".audio", path, [.. "SLAU"u8, 1, mode, codec, 0]);
        };
    }

    private static Action<string, FontSource[]> PlanFont(AssetBuild build, string directory, JsonObject config)
    {
        const int maxPixelSize = 1024;
        int size = config.Required("pixelSize").GetValue<int>();
        if (size is < 1 or > maxPixelSize)
        {
            throw new InvalidDataException(SR.FontPixelSizeOutOfRange(maxPixelSize));
        }
        bool kerning = config.ContainsKey("kerning") && config.Required("kerning").GetValue<bool>();
        string[] ranges = ReadList("ranges").Select(item => item?.GetValue<string>()
            ?? throw new InvalidDataException(SR.UnicodeRangeExpected)).ToArray();
        string[] files = ReadList("characterFiles").Select(item => AssetFiles.Resolve(directory,
            item?.GetValue<string>() ?? throw new InvalidDataException(SR.ResourcePropertyValueExpectedNonempty("characterFiles")))).ToArray();
        string? characters = config.ContainsKey("characters") ? config.Required("characters").GetValue<string>() : null;
        if (characters is "" || (characters is null && ranges.Length == 0 && files.Length == 0))
        {
            throw new InvalidDataException(SR.UnicodeSelectionRequired);
        }

        string options = "font:" + config.ToJsonString();
        return (key, sources) => build.Add([key + ".png", key + ".font"], [.. sources.Select(source => source.Path), .. files], options,
            destination => FontAtlasBuilder.Write(key, destination, sources, size, FontCharacters.Select(ranges, characters ?? "", files), kerning));

        JsonArray ReadList(string name)
        {
            JsonArray items = config.ArrayOrEmpty(name);
            if (items.Count == 0 && config.ContainsKey(name))
            {
                throw new InvalidDataException(SR.ResourcePropertyValueExpectedNonempty(name));
            }
            return items;
        }
    }

    private static void PlanImages(AssetBuild build, string directory, string key, JsonObject config, string? packing)
    {
        SortedDictionary<string, string> images = new(StringComparer.Ordinal);
        void Add(string name, string file)
        {
            ValidateName(name);
            if (!images.TryAdd(name, file))
            {
                throw new InvalidDataException(SR.SpriteRegionInvalidOrDuplicate(name));
            }
        }

        static void ValidateName(string name)
        {
            AssetFiles.ValidateKey(name);
            if (name.Any(char.IsWhiteSpace) || name[0] == '#' || name == "size")
            {
                throw new InvalidDataException(SR.SpriteRegionInvalidOrDuplicate(name));
            }
        }

        if (config.ContainsKey("regions"))
        {
            if (config.ContainsKey("source"))
            {
                throw new InvalidDataException(SR.AtlasSourceOrRegionsConflict);
            }
            JsonObject regions = config.Required("regions").AsObject();
            foreach (string name in regions.Select(pair => pair.Key))
            {
                Add(name, AssetFiles.Resolve(directory, regions.Text(name)));
            }
        }
        else
        {
            foreach ((string root, string file) in AssetFiles.SelectFiles(directory, config.Required("source"), false))
            {
                if (!build.IsOutput(file))
                {
                    Add(Path.ChangeExtension(AssetFiles.Relative(root, file), null), file);
                }
            }
        }
        if (images.Count == 0)
        {
            throw new InvalidDataException(SR.NoImagesMatched);
        }

        string outputName = Path.GetFileName(key);
        IEnumerable<AtlasEntry> DecodeImages() => images.Select(pair => DecodeSprite(pair.Key, pair.Value));
        if (packing is null)
        {
            build.Add([key + ".png", key + ".txt"], [.. images.Values], string.Join('\n', images.Keys),
                destination => AtlasPacker.Write(outputName, DecodeImages(), destination));
            return;
        }

        List<string> aliases = [];
        if (config.ContainsKey("aliases"))
        {
            JsonObject mapping = config.Required("aliases").AsObject();
            foreach (string alias in mapping.Select(pair => pair.Key).Order(StringComparer.Ordinal))
            {
                ValidateName(alias);
                if (images.ContainsKey(alias))
                {
                    throw new InvalidDataException(SR.SpriteRegionInvalidOrDuplicate(alias));
                }
                string original = mapping.Text(alias);
                if (!images.ContainsKey(original))
                {
                    throw new InvalidDataException(SR.AliasRequiresOriginal(alias, original));
                }
                aliases.Add($"alias {alias} {original}");
            }
        }

        bool packed = packing == "atlas";
        if (!packed)
        {
            foreach ((string name, string file) in images)
            {
                build.Copy($"{key}/{name}.png", file);
            }
        }

        string descriptor = key + ".sprites";
        string options = string.Join('\n', images.Keys.Concat(aliases));
        build.Add(packed ? [descriptor, key + ".png"] : [descriptor], packed ? [.. images.Values] : [], options, destination =>
        {
            var regions = packed ? AtlasPacker.WriteImage(outputName, DecodeImages(), destination).Regions : null;
            using StreamWriter writer = File.CreateText(Path.Combine(destination, outputName + ".sprites"));
            writer.WriteLine("# salix-sprites v1");
            writer.WriteLine($"packing {packing}");
            foreach (string name in images.Keys)
            {
                writer.WriteLine(regions is null ? $"sprite {name}" : $"sprite {name} {AtlasPacker.FormatRegion(regions[name])}");
            }
            foreach (string alias in aliases)
            {
                writer.WriteLine(alias);
            }
        });
    }

    private static void PlanShader(AssetBuild build, string key, string source, string stage, string entry)
    {
        string output = key + ".spv";
        build.Add([output], [source], $"{stage}:{entry}",
            destination => ShaderCompiler.Compile(source, stage, entry, Path.Combine(destination, Path.GetFileName(output))),
            () => ShaderCompiler.Includes(source, stage, entry));
    }

    internal static AtlasEntry DecodeSprite(string name, string path)
    {
        try
        {
            using FileStream stream = File.OpenRead(path);
            ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
            return new AtlasEntry(name, image.Width, image.Height, image.Data);
        }
        catch (Exception exception)
        {
            throw new InvalidDataException(SR.ImageDecodeFailed(path, exception.Message), exception);
        }
    }
}
