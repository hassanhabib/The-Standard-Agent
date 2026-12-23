// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json.Nodes;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Versions;

// A version written to a folder of its own, with every path in its document that names a file or
// a folder of the version made absolute, so FromJson reads the version's files and nothing else.
// Deleted when disposed.
internal sealed class MaterializedVersion : IDisposable
{
    private MaterializedVersion(string root, string document)
    {
        this.Root = root;
        this.Document = document;
    }

    public string Root { get; }

    public string Document { get; }

    public static MaterializedVersion Create(
        ImprovementVersion version,
        Func<JsonObject, JsonObject>? reshape = null)
    {
        string root = Path.Combine(
            Path.GetTempPath(), "standard-agents-improvement", Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(root);

        foreach ((string path, string content) in version.Files)
        {
            string target = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, content);
        }

        JsonObject document = JsonNode.Parse(version.Document)!.AsObject();

        if (reshape is not null)
        {
            document = reshape(document);
        }

        Resolve(document, root, version.Files.Keys.ToArray());

        return new MaterializedVersion(root, document.ToJsonString());
    }

    // The version's document with every path that names one of its files made absolute under
    // root, for a version whose files already sit in root (a version folder on disk).
    public static string ResolveIn(ImprovementVersion version, string root)
    {
        JsonObject document = JsonNode.Parse(version.Document)!.AsObject();
        Resolve(document, root, version.Files.Keys.ToArray());

        return document.ToJsonString();
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(this.Root, recursive: true);
        }
        catch (IOException)
        {
            // A folder a process still holds is left for the temp cleaner; the run is unaffected.
        }
    }

    private static void Resolve(JsonNode? node, string root, string[] files)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                foreach (string key in jsonObject.Select(pair => pair.Key).ToArray())
                {
                    if (Absolute(jsonObject[key], root, files) is string absolute)
                    {
                        jsonObject[key] = absolute;
                    }
                    else
                    {
                        Resolve(jsonObject[key], root, files);
                    }
                }

                break;

            case JsonArray jsonArray:
                for (int index = 0; index < jsonArray.Count; index++)
                {
                    if (Absolute(jsonArray[index], root, files) is string absolute)
                    {
                        jsonArray[index] = absolute;
                    }
                    else
                    {
                        Resolve(jsonArray[index], root, files);
                    }
                }

                break;
        }
    }

    private static string? Absolute(JsonNode? node, string root, string[] files)
    {
        if (node is not JsonValue value || value.TryGetValue(out string? text) is false)
        {
            return null;
        }

        string path = text.Replace('\\', '/').TrimEnd('/');

        bool named = files.Any(file =>
            file == path || file.StartsWith(path + "/", StringComparison.Ordinal));

        return named ? Path.Combine(root, path) : null;
    }
}
