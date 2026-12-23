// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json.Nodes;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Versions;

// An agent composed in code, as a version (SPEC.md §4.16): its skill folders are the version's
// files and its document names them, so the one entry a candidate can rewrite is its skills.
// One folder is skills/; several are skills/1/, skills/2/ and so on, in registration order.
internal static class SelfVersion
{
    public const string SkillsEntry = "skills";

    public static ImprovementVersion From(StandardAgent agent)
    {
        IReadOnlyList<string> folders = agent.SkillFolders;
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);
        string[] prefixes = Prefixes(folders.Count);

        for (int index = 0; index < folders.Count; index++)
        {
            if (Directory.Exists(folders[index]) is false)
            {
                continue;
            }

            foreach (string file in Directory.EnumerateFiles(folders[index], "*.md", SearchOption.AllDirectories))
            {
                string path = Path.GetRelativePath(folders[index], file).Replace('\\', '/');
                files[$"{prefixes[index]}/{path}"] = File.ReadAllText(file);
            }
        }

        var document = new JsonObject
        {
            ["name"] = "self",
            [SkillsEntry] = prefixes.Length == 1
                ? prefixes[0]
                : new JsonArray([.. prefixes.Select(prefix => (JsonNode)prefix)])
        };

        return new ImprovementVersion("V1", Parent: null, document.ToJsonString(), files);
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

    private static string[] Prefixes(int count) =>
        count == 1
            ? [SkillsEntry]
            : [.. Enumerable.Range(1, count).Select(number => $"{SkillsEntry}/{number}")];
}
