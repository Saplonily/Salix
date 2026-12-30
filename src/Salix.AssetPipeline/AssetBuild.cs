using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Salix.AssetPipeline;

internal sealed class AssetBuild
{
    private sealed class Job
    {
        internal required string[] Outputs { get; init; }
        internal required string[] Inputs { get; init; }
        internal required string Options { get; init; }
        internal required Action<string> Write { get; init; }
        internal Func<string[]>? Dependencies { get; init; }
    }

    private readonly string _output;
    private readonly string _cache;
    private readonly List<Job> _jobs = [];
    private readonly HashSet<string> _outputs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _hashes = new(AssetFiles.PathComparer);

    internal AssetBuild(string outputDirectory)
    {
        _output = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDirectory));
        _cache = _output + ".salix-cache.json";
    }

    internal bool IsOutput(string path)
    {
        string relative = AssetFiles.Relative(_output, path);
        return AssetFiles.PathComparer.Equals(path, _cache) ||
            (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith("../", StringComparison.Ordinal));
    }

    internal void RequireInput(string path)
    {
        if (IsOutput(path))
        {
            throw new InvalidDataException(SR.InputOverlapsBuildOutput(path));
        }
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(SR.InputFileNotFound(path), path);
        }
    }

    internal void Copy(string output, string input) => Copy(output, input, []);

    internal void Copy(string output, string input, byte[] header)
        => Add([output], [input], "copy:" + Convert.ToHexString(header), directory =>
        {
            // PreserveNewest needs the build time even if a replacement source has an older timestamp.
            using FileStream source = File.OpenRead(input);
            using FileStream destination = File.Create(Path.Combine(directory, Path.GetFileName(output)));
            destination.Write(header);
            source.CopyTo(destination);
        });

    internal void Add(string[] outputs, string[] inputs, string options, Action<string> write, Func<string[]>? dependencies = null)
    {
        foreach (string input in inputs)
        {
            RequireInput(input);
        }
        foreach (string output in outputs)
        {
            if (!_outputs.Add(AssetFiles.ValidateKey(output)))
            {
                throw new InvalidDataException(SR.OutputAlreadyProduced(output));
            }
        }
        _jobs.Add(new Job { Inputs = inputs, Outputs = outputs, Options = options, Write = write, Dependencies = dependencies });
    }

    internal IReadOnlyCollection<string> Execute()
    {
        foreach (string output in _outputs)
        {
            for (int slash = output.IndexOf('/'); slash >= 0; slash = output.IndexOf('/', slash + 1))
            {
                if (_outputs.Contains(output[..slash]))
                {
                    throw new InvalidDataException(SR.OutputFileDirectoryConflict(output[..slash]));
                }
            }
        }

        var format = ManifestJsonContext.Default.DictionaryStringBuildRecord;
        Dictionary<string, BuildRecord> previous = File.Exists(_cache)
            ? JsonSerializer.Deserialize(File.ReadAllBytes(_cache), format) ?? throw new InvalidDataException(SR.BuildCacheInvalid(_cache))
            : [];
        Dictionary<string, BuildRecord> next = new(StringComparer.Ordinal);
        string staging = Directory.CreateTempSubdirectory("salix-build-").FullName;
        try
        {
            foreach (Job job in _jobs)
            {
                string id = job.Outputs[0];
                if (previous.TryGetValue(id, out BuildRecord? record) && record.Dependencies.All(File.Exists) &&
                    record.Fingerprint == Fingerprint(job, record.Dependencies) &&
                    job.Outputs.All(file => record.Outputs.TryGetValue(file, out string? hash) && MatchesOutput(file, hash)))
                {
                    next.Add(id, record);
                    continue;
                }

                try
                {
                    string[] dependencies = job.Dependencies?.Invoke() ?? [];
                    foreach (string path in dependencies)
                    {
                        RequireInput(path);
                    }
                    string destination = Path.GetDirectoryName(Path.Combine(staging, id))!;
                    Directory.CreateDirectory(destination);
                    string fingerprint = Fingerprint(job, dependencies);
                    job.Write(destination);
                    next.Add(id, new BuildRecord
                    {
                        Fingerprint = fingerprint,
                        Dependencies = dependencies,
                        Outputs = job.Outputs.ToDictionary(file => file, file => Digest(Path.Combine(staging, file)))
                    });
                }
                catch (Exception error)
                {
                    throw new InvalidDataException(SR.BuildJobFailed(id, error.Message), error);
                }
            }

            if (!File.Exists(_cache) || next.Count != previous.Count || next.Any(pair => previous.GetValueOrDefault(pair.Key) != pair.Value))
            {
                Publish(staging, previous.Values);
                File.WriteAllBytes(_cache, JsonSerializer.SerializeToUtf8Bytes(next, format));
            }
        }
        finally
        {
            Directory.Delete(staging, recursive: true);
        }
        return _outputs;
    }

    private void Publish(string staging, IEnumerable<BuildRecord> previous)
    {
        Directory.CreateDirectory(_output);
        HashSet<string> current = new(_outputs, AssetFiles.PathComparer);
        foreach ((string file, string hash) in previous.SelectMany(record => record.Outputs))
        {
            if (!current.Contains(AssetFiles.ValidateKey(file)) && MatchesOutput(file, hash))
            {
                string path = Path.Combine(_output, file);
                File.Delete(path);
                string directory = Path.GetDirectoryName(path)!;
                while (directory != _output && !Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    Directory.Delete(directory);
                    directory = Path.GetDirectoryName(directory)!;
                }
            }
        }
        foreach (string path in Directory.EnumerateFiles(staging, "*", SearchOption.AllDirectories))
        {
            string destination = Path.Combine(_output, Path.GetRelativePath(staging, path));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(path, destination, overwrite: true);
        }
    }

    private string Fingerprint(Job job, string[] dependencies)
    {
        StringBuilder text = new();
        text.AppendLine(typeof(AssetBuild).Module.ModuleVersionId.ToString()).AppendJoin('\0', job.Outputs).AppendLine().AppendLine(job.Options);
        foreach (string path in job.Inputs.Concat(dependencies))
        {
            if (!_hashes.TryGetValue(path, out string? hash))
            {
                hash = Digest(path);
                _hashes.Add(path, hash);
            }
            text.Append(path).Append('\0').AppendLine(hash);
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private bool MatchesOutput(string file, string hash)
    {
        string path = Path.Combine(_output, file);
        return File.Exists(path) && Digest(path) == hash;
    }

    private static string Digest(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
