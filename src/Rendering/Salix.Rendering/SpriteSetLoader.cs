using System.Text;
using Salix.IO;
using Salix.Resource;

namespace Salix.Rendering;

/// <summary>Loads a complete sprite set and its private textures from a packed or loose layout.</summary>
public sealed class SpriteSetLoader
{
    private readonly Texture2DLoader _textureLoader;

    public SpriteSetLoader(RenderingDevice device)
    {
        _textureLoader = new Texture2DLoader(device, new PngImageDecoder());
    }

    public SpriteSet Load<TKey>(TKey key, IBlobSource<(TKey Key, SpriteSetPart Part, string? Name)> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        using StringReader reader = new(Encoding.UTF8.GetString(source.ReadAllBytes((key, SpriteSetPart.Metadata, null))));
        if (reader.ReadLine()?.TrimStart('\uFEFF').Trim() != "# salix-sprites v1")
        {
            throw new InvalidDataException(SR.SpriteSetHeaderInvalid);
        }
        bool packed = reader.ReadLine()?.Trim() switch
        {
            "packing atlas" => true,
            "packing none" => false,
            _ => throw new InvalidDataException(SR.SpriteSetPackingInvalid)
        };

        Dictionary<string, Sprite> sprites = new(StringComparer.Ordinal);
        Dictionary<string, string> aliases = new(StringComparer.Ordinal);
        List<Texture2D> textures = [];
        SpriteSet set = new(sprites, textures);
        try
        {
            Texture2D? atlas = packed ? LoadTexture(SpriteSetPart.Atlas, null) : null;
            int lineNumber = 2;
            while (reader.ReadLine() is string line)
            {
                lineNumber++;
                string[] fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (fields.Length == 0)
                {
                    continue;
                }
                if (fields is ["alias", string alias, string target] && ValidName(alias) && aliases.TryAdd(alias, target))
                {
                    continue;
                }
                if (fields.Length != (packed ? 6 : 2) || fields[0] != "sprite" || !ValidName(fields[1]) || sprites.ContainsKey(fields[1]))
                {
                    throw new InvalidDataException(SR.SpriteEntryInvalid(lineNumber, line));
                }

                string name = fields[1];
                TextureRegion region;
                if (atlas is null)
                {
                    region = new TextureRegion(LoadTexture(SpriteSetPart.Image, name));
                }
                else
                {
                    if (!RegionMetadata.TryParse(fields.AsSpan(2), atlas, out var rectangle))
                    {
                        throw new InvalidDataException(SR.SpriteEntryInvalid(lineNumber, line));
                    }
                    region = new TextureRegion(atlas, rectangle);
                }
                sprites.Add(name, new Sprite(region));
            }

            if (sprites.Count == 0)
            {
                throw new InvalidDataException(SR.SpriteSetEmpty);
            }
            foreach ((string alias, string original) in aliases)
            {
                if (aliases.ContainsKey(original) || !sprites.TryGetValue(original, out Sprite? sprite) || !sprites.TryAdd(alias, sprite))
                {
                    throw new InvalidDataException(SR.SpriteAliasInvalid(alias, original));
                }
            }
            return set;
        }
        catch
        {
            set.Dispose();
            throw;
        }

        Texture2D LoadTexture(SpriteSetPart part, string? name)
        {
            Texture2D texture = _textureLoader.Load((key, part, name), source);
            textures.Add(texture);
            return texture;
        }
    }

    private static bool ValidName(string name)
        => name != "size" && !name.StartsWith('#') && name.IndexOfAny(['\\', ':', '*', '?', '"', '<', '>', '|']) < 0 &&
            !name.Any(char.IsControl) && name.Split('/').All(part => part.Length > 0 && !part.EndsWith('.'));
}
