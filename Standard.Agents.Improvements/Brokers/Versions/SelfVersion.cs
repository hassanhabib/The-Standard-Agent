// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json.Nodes;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Versions;

// An agent composed in code, as a version (SPEC.md §4.16, §4.17): its skill folders are the
// version's files and its document names them. One folder is skills/; several are skills/1/,
// skills/2/ and so on, in registration order. When the host gives the agent its own code, its data
// or a choice of brains, those are in it too: code/, data/, and the model it runs beside the
// frozen list of the ones it may choose.
internal static class SelfVersion
{
    public const string SkillsEntry = "skills";
    public const string CodeEntry = "code";
    public const string DataEntry = "data";
    public const string ModelEntry = "model";
    public const string ModelsEntry = "models";

    public static ImprovementVersion From(StandardAgent agent, SelfSource? source = null)
    {
        IReadOnlyList<string> folders = agent.SkillFolders;
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        string[] prefixes = Prefixes(folders.Count);
        var document = new JsonObject { ["name"] = "self" };

        for (int index = 0; index < folders.Count; index++)
        {
            Read(folders[index], "*.md", prefixes[index], files);
        }

        if (prefixes.Length > 0)
        {
            document[SkillsEntry] = prefixes.Length == 1
                ? prefixes[0]
                : new JsonArray([.. prefixes.Select(prefix => (JsonNode)prefix)]);
        }

        if (source?.CodeFolder is string codeFolder)
        {
            Read(codeFolder, "*.cs", CodeEntry, files);
            document[CodeEntry] = CodeEntry;
        }

        if (source?.DataFolder is string dataFolder)
        {
            Read(dataFolder, "*", DataEntry, files);
            document[DataEntry] = DataEntry;
        }

        if (source is { Models.Count: > 0 })
        {
            document[ModelEntry] = agent.BrainModel;
            document[ModelsEntry] = new JsonArray([.. source.Models.Prepend(agent.BrainModel!).Distinct().Select(model => (JsonNode)model)]);
        }

        return new ImprovementVersion("V1", Parent: null, document.ToJsonString(), files);
    }

    // The source files of the version's own code, by path. Empty when it carries none.
    public static IReadOnlyDictionary<string, string> Code(ImprovementVersion version) =>
        Under(version, CodeEntry, keepPrefix: true);

    // The version's data files, by the name its code reads them by.
    public static IReadOnlyDictionary<string, string> Data(ImprovementVersion version) =>
        Under(version, DataEntry, keepPrefix: false);

    // The model the version runs, or null when it was given no choice of one.
    public static string? Model(ImprovementVersion version) =>
        JsonNode.Parse(version.Document)?[ModelsEntry] is null
            ? null
            : JsonNode.Parse(version.Document)?[ModelEntry]?.GetValue<string>();

    // Which natures a change touches: where its files live, and whether it names a brain.
    public static Nature NaturesOf(ProposalChange change)
    {
        Nature natures = change.SetEntries?.ContainsKey(ModelEntry) is true ? Nature.Brain : Nature.None;

        foreach (string path in (change.WriteFiles?.Keys ?? []).Concat(change.DeleteFiles ?? []))
        {
            natures |= path.StartsWith(CodeEntry + "/", StringComparison.Ordinal) ? Nature.Code : Nature.Data;
        }

        return natures;
    }

    // The document entries that open a set of natures, of the ones this version carries.
    public static IReadOnlyList<string> EntriesOf(Nature natures, ImprovementVersion version)
    {
        JsonObject document = JsonNode.Parse(version.Document)!.AsObject();

        return
        [
            .. new (Nature Nature, string Entry)[]
                {
                    (Nature.Data, SkillsEntry),
                    (Nature.Data, DataEntry),
                    (Nature.Code, CodeEntry),
                    (Nature.Brain, ModelEntry)
                }
                .Where(pair => natures.HasFlag(pair.Nature) && document.ContainsKey(pair.Entry))
                .Select(pair => pair.Entry)
        ];
    }

    // The folders a version's skills sit in under root, one per folder the agent had.
    public static IReadOnlyList<string> Folders(ImprovementVersion version, string root)
    {
        JsonNode? skills = JsonNode.Parse(version.Document)?[SkillsEntry];

        IEnumerable<string> prefixes = skills switch
        {
            JsonArray array => array.Select(node => node?.GetValue<string>() ?? string.Empty),
            JsonValue value => [value.GetValue<string>()],
            _ => []
        };

        return [.. prefixes.Select(prefix => Path.Combine(root, prefix))];
    }

    // Writes a version's skill files under root, so its folders can be read after the version's
    // own materialized copy is gone.
    public static IReadOnlyList<string> Write(ImprovementVersion version, string root)
    {
        foreach ((string path, string content) in version.Files)
        {
            string target = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, content);
        }

        return Folders(version, root);
    }

    private static void Read(string folder, string pattern, string prefix, IDictionary<string, string> files)
    {
        if (Directory.Exists(folder) is false)
        {
            return;
        }

        foreach (string file in Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories))
        {
            files[$"{prefix}/{Path.GetRelativePath(folder, file).Replace('\\', '/')}"] = File.ReadAllText(file);
        }
    }

    private static IReadOnlyDictionary<string, string> Under(
        ImprovementVersion version, string entry, bool keepPrefix)
    {
        if (JsonNode.Parse(version.Document)?[entry] is not JsonValue value
            || value.TryGetValue(out string? folder) is false)
        {
            return new Dictionary<string, string>();
        }

        string prefix = folder.TrimEnd('/') + "/";

        return version.Files
            .Where(file => file.Key.StartsWith(prefix, StringComparison.Ordinal))
            .ToDictionary(file => keepPrefix ? file.Key : file.Key[prefix.Length..], file => file.Value);
    }

    private static string[] Prefixes(int count) =>
        count <= 1
            ? [.. Enumerable.Repeat(SkillsEntry, count)]
            : [.. Enumerable.Range(1, count).Select(number => $"{SkillsEntry}/{number}")];
}

// What the host gave an agent of itself to rewrite, beyond its skills.
internal sealed record SelfSource(string? CodeFolder, string? DataFolder, IReadOnlyList<string> Models);
