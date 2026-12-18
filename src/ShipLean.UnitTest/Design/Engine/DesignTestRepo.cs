using ShipLean.Application.Features.Design;
using ShipLean.Contracts.Design;
using ShipLean.TestSupport;

namespace ShipLean.UnitTest.Design.Engine;

// The files of a repository as the engine gets them: every path, and the text of the ones that were read. Each change returns a new copy.
internal sealed class DesignTestRepo
{
    private static readonly string[] TextExtensions = [".md", ".css", ".svg", ".json"];

    private readonly IReadOnlyDictionary<string, string?> _files;
    private readonly bool _truncated;

    private DesignTestRepo(IReadOnlyDictionary<string, string?> files, bool truncated)
    {
        _files = files;
        _truncated = truncated;
    }

    public static DesignTestRepo Aurora()
    {
        var root = Path.Combine(RepoPaths.Root, "src", "ShipLean.TestSupport", "TaskChanges", "repos", "acme", "aurora", "files", "main");
        return FromFolder(root, root);
    }

    public static DesignTestRepo FromFolder(string root, params string[] folders)
    {
        var files = new Dictionary<string, string?>();
        foreach (var path in folders.SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)))
        {
            var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
            files[relative] = TextExtensions.Contains(Path.GetExtension(path)) ? File.ReadAllText(path) : null;
        }

        return new DesignTestRepo(files, false);
    }

    public DesignTestRepo Set(string path, string? text) => With(files => files[path] = text);

    public DesignTestRepo Edit(string path, string from, string to)
    {
        var text = _files[path] ?? throw new InvalidOperationException($"{path} has no text");
        if (!text.Contains(from, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{path} has no '{from}'");
        }

        return Set(path, text.Replace(from, to, StringComparison.Ordinal));
    }

    public DesignTestRepo Remove(string path) => With(files => files.Remove(path));

    public DesignTestRepo RemoveFolder(string folder)
        => With(files =>
        {
            foreach (var path in files.Keys.Where(p => p.StartsWith(folder + "/", StringComparison.Ordinal)).ToList())
            {
                files.Remove(path);
            }
        });

    public DesignTestRepo Truncate() => new(_files, true);

    public DesignReading Rate()
    {
        var engine = new DesignEngine();
        var parsed = engine.ParseManifest(_files[DesignRules.ManifestPath] ?? throw new InvalidOperationException("no manifest"));
        var manifest = parsed.Manifest ?? throw new InvalidOperationException($"manifest {parsed.Problem}");
        var texts = _files.Where(f => f.Value is not null).ToDictionary(f => f.Key, f => f.Value!);
        return engine.Rate(manifest, new DesignFiles(_files.Keys.ToHashSet(), _truncated, texts));
    }

    public DesignCheckResult Check(string id) => Rate().Checks.Single(c => c.Id == id);

    public DesignCheckState State(string id) => Check(id).State;

    private DesignTestRepo With(Action<Dictionary<string, string?>> change)
    {
        var copy = new Dictionary<string, string?>(_files);
        change(copy);
        return new DesignTestRepo(copy, _truncated);
    }
}
