using System.Text.Json;
using System.Text.Json.Nodes;

namespace Salix.AssetPipeline;

internal sealed class AssetProject
{
    private readonly HashSet<string> _visited = new(AssetFiles.PathComparer);
    private readonly List<string> _chain = [];
    private readonly Dictionary<string, string> _profiles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _keys = new(StringComparer.Ordinal);
    private readonly List<(string File, JsonObject Declaration)> _declarations = [];
    private readonly AssetBuild _build;
    private readonly ShaderTarget[] _shaderTargets;

    internal AssetProject(string outputDirectory, ShaderTarget[] shaderTargets)
    {
        _build = new AssetBuild(outputDirectory);
        _shaderTargets = shaderTargets;
    }

    internal IReadOnlyCollection<string> Build(IEnumerable<string> projects, string? profile)
    {
        foreach (string project in projects)
        {
            Import(Path.GetFullPath(project));
        }
        string packing = profile is null ? "atlas" : _profiles.GetValueOrDefault(profile)
            ?? throw new InvalidDataException(SR.ProfileNotFound(profile));

        foreach ((string file, JsonObject declaration) in _declarations)
        {
            try
            {
                Expand(file, declaration, packing);
            }
            catch (Exception error)
            {
                throw new InvalidDataException(SR.AssetProjectFailure(file, error.Message), error);
            }
        }
        return _build.Execute();
    }

    private void Import(string file)
    {
        if (_chain.Contains(file, AssetFiles.PathComparer))
        {
            throw new InvalidDataException(SR.ImportCycleDetected(string.Join(" -> ", _chain.Append(file))));
        }
        if (!_visited.Add(file))
        {
            return;
        }
        _build.RequireInput(file);
        _chain.Add(file);
        string directory = Path.GetDirectoryName(file)!;
        JsonObject document;
        try
        {
            document = JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })
                ?.AsObject() ?? throw new InvalidDataException(SR.ResourceProjectObjectExpected);
            document.AllowOnly("$schema", "version", "imports", "profiles", "resources");
            if (document.ContainsKey("$schema"))
            {
                document.Text("$schema");
            }
            if (document["version"]?.GetValue<int>() != 1)
            {
                throw new InvalidDataException(SR.ResourceProjectVersionExpected);
            }
            if (document.ContainsKey("profiles"))
            {
                ReadProfiles(document.Required("profiles").AsObject());
            }
            foreach (JsonNode? node in document.ArrayOrEmpty("resources"))
            {
                _declarations.Add((file, node?.AsObject() ?? throw new InvalidDataException(SR.ResourceDeclarationExpected)));
            }
        }
        catch (Exception error)
        {
            throw new InvalidDataException(SR.AssetProjectFailure(file, error.Message), error);
        }

        foreach (JsonNode? node in document.ArrayOrEmpty("imports"))
        {
            string? pattern = node?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(pattern))
            {
                throw new InvalidDataException(SR.ImportPathExpected(file));
            }
            if (!pattern.Contains('*'))
            {
                Import(AssetFiles.Resolve(directory, pattern));
                continue;
            }
            foreach (string path in AssetFiles.Glob(directory, pattern))
            {
                if (!AssetFiles.PathComparer.Equals(file, path) && !_build.IsOutput(path))
                {
                    Import(path);
                }
            }
        }
        _chain.RemoveAt(_chain.Count - 1);
    }

    private void ReadProfiles(JsonObject profiles)
    {
        foreach ((string name, JsonNode? node) in profiles)
        {
            JsonObject settings = node?.AsObject() ?? throw new InvalidDataException(SR.ProfileInvalid(name));
            settings.AllowOnly("packaging", "sprites");
            if (settings.Text("packaging", "loose") != "loose")
            {
                throw new InvalidDataException(SR.LoosePackagingOnly);
            }
            JsonObject sprites = settings.ContainsKey("sprites") ? settings.Required("sprites").AsObject() : new();
            sprites.AllowOnly("packing");
            string mode = sprites.Text("packing", "atlas");
            if (mode is not ("atlas" or "none") || string.IsNullOrWhiteSpace(name) || !_profiles.TryAdd(name, mode))
            {
                throw new InvalidDataException(SR.ProfileInvalidOrDuplicate(name, mode));
            }
        }
    }

    private void Expand(string file, JsonObject declaration, string packing)
    {
        string directory = Path.GetDirectoryName(file)!;
        string type = declaration.Text("type");
        string[] modes = ["key", "variants", "perFile"];
        if (modes.Count(declaration.ContainsKey) != 1)
        {
            throw new InvalidDataException(SR.ResourceSelectorExactlyOneRequired);
        }
        declaration.Remove("type");
        string[] fields = AssetCompiler.Fields(type);
        void Register(string key)
        {
            AssetFiles.ValidateKey(key);
            if (!_keys.TryAdd(key, file))
            {
                throw new InvalidDataException(SR.ResourceKeyDuplicate(key, _keys[key]));
            }
        }

        void Add(string key, JsonObject properties)
        {
            Register(key);
            try
            {
                AssetCompiler.Plan(_build, directory, type, key, properties, packing, _shaderTargets);
            }
            catch (Exception error)
            {
                throw new InvalidDataException(SR.ResourcePlanFailed(key, error.Message), error);
            }
        }

        if (declaration.ContainsKey("key"))
        {
            string key = declaration.Text("key");
            declaration.Remove("key");
            declaration.AllowOnly(fields);
            Add(key, declaration);
        }
        else if (declaration.ContainsKey("variants"))
        {
            JsonObject variants = declaration.Required("variants").AsObject();
            declaration.Remove("variants");
            declaration.AllowOnly(fields);
            if (variants.Count == 0)
            {
                throw new InvalidDataException(SR.VariantsRequired);
            }
            foreach ((string key, JsonNode? node) in variants)
            {
                JsonObject overrides = node?.AsObject() ?? throw new InvalidDataException(SR.VariantInvalid(key));
                overrides.AllowOnly(fields);
                JsonObject merged = declaration.DeepClone().AsObject();
                foreach ((string name, JsonNode? value) in overrides)
                {
                    merged[name] = value?.DeepClone();
                }
                Add(key, merged);
            }
        }
        else
        {
            if (declaration.ContainsKey("source") || (type == "bitmapFont" && declaration.ContainsKey("sources")))
            {
                throw new InvalidDataException(SR.PerFileSourceNotAllowed);
            }
            JsonObject perFile = declaration.Required("perFile").AsObject();
            declaration.Remove("perFile");
            declaration.AllowOnly(fields);
            string template = AssetFiles.ValidateTemplate(perFile.Text("key"));
            Action<string, string> plan = AssetCompiler.SingleFile(_build, directory, type, declaration);
            foreach ((string root, string path) in AssetFiles.SelectFiles(directory, perFile, true))
            {
                if (!_build.IsOutput(path))
                {
                    string key = AssetFiles.ExpandKey(template, AssetFiles.Relative(root, path));
                    Register(key);
                    plan(key, path);
                }
            }
        }
    }
}
