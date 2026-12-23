// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Snapshots;

// Each version is a folder: versions/V2/agent.json, its files beside it, and version.json saying
// which version it is and which one it came from. A version folder is exactly what a host points
// StandardAgent.FromJsonFile at to adopt it.
public sealed class FileSnapshotBroker : ISnapshotBroker
{
    private const string DocumentFile = "agent.json";
    private const string ManifestFile = "version.json";
    private readonly string root;

    public FileSnapshotBroker(string root) =>
        this.root = Path.GetFullPath(root);

    public async ValueTask WriteVersionAsync(ImprovementVersion version)
    {
        string folder = Path.Combine(this.root, "versions", version.Name);

        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }

        Directory.CreateDirectory(folder);
        await File.WriteAllTextAsync(Path.Combine(folder, DocumentFile), version.Document);

        foreach ((string path, string content) in version.Files)
        {
            string target = Path.Combine(folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await File.WriteAllTextAsync(target, content);
        }

        var manifest = new VersionManifest(version.Name, version.Parent, version.Identity);

        await File.WriteAllTextAsync(
            Path.Combine(folder, ManifestFile),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
    }

    public async ValueTask<ImprovementVersion?> ReadVersionAsync(string name)
    {
        string folder = Path.Combine(this.root, "versions", name);

        if (Directory.Exists(folder) is false)
        {
            return null;
        }

        VersionManifest manifest = JsonSerializer.Deserialize<VersionManifest>(
            await File.ReadAllTextAsync(Path.Combine(folder, ManifestFile)))!;

        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            string path = Path.GetRelativePath(folder, file).Replace('\\', '/');

            if (path is DocumentFile or ManifestFile)
            {
                continue;
            }

            files[path] = await File.ReadAllTextAsync(file);
        }

        return new ImprovementVersion(
            manifest.Name,
            manifest.Parent,
            await File.ReadAllTextAsync(Path.Combine(folder, DocumentFile)),
            files)
        {
            Identity = manifest.Identity
        };
    }

    private sealed record VersionManifest(string Name, string? Parent, string Identity);
}
