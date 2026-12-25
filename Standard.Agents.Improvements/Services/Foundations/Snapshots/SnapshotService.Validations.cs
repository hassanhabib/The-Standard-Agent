// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json;
using System.Text.Json.Nodes;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Foundations.Snapshots;

public partial class SnapshotService
{
    private static readonly string[] reservedFiles = ["agent.json", "version.json"];

    private static void ValidateVersion(ImprovementVersion version)
    {
        if (version is null)
        {
            throw new InvalidSnapshotException(message: "The version is required.");
        }

        ValidateName(version.Name);

        if (version.Files is null)
        {
            throw new InvalidSnapshotException(message: $"Version '{version.Name}' carries no file list.");
        }

        ParseDocument(version.Document);
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidSnapshotException(message: "A version needs a name.");
        }
    }

    private static void ValidateRetrieved(string name, ImprovementVersion? version)
    {
        if (version is null)
        {
            throw new InvalidSnapshotException(message: $"No version named '{name}' was saved.");
        }

        if (Identify(version) != version.Identity)
        {
            throw new InvalidSnapshotException(
                message: $"The version loaded as '{name}' is not the version that was saved: "
                    + $"its identity is {Identify(version)[..12]}, the saved one is "
                    + $"{(version.Identity.Length >= 12 ? version.Identity[..12] : version.Identity)}.");
        }
    }

    private static void ValidateMutableEntries(IReadOnlyList<string> mutableEntries)
    {
        foreach (string entry in mutableEntries ?? [])
        {
            if (VersionSurface.OpenableEntries.Contains(entry) is false)
            {
                throw new InvalidSnapshotException(
                    message: $"The '{entry}' entry cannot be opened to change: only "
                        + $"{string.Join(", ", VersionSurface.OpenableEntries)} can be.");
            }
        }
    }

    private static void ValidateChangeIsNotEmpty(ProposalChange change)
    {
        if (change is null || change.IsEmpty)
        {
            throw new InvalidSnapshotException(message: "The change changes nothing.");
        }
    }

    private static void ValidateEntryIsMutable(string entry, IReadOnlyList<string> mutableEntries)
    {
        if (mutableEntries.Contains(entry) is false)
        {
            throw new InvalidSnapshotException(
                message: $"The '{entry}' entry is frozen: a candidate may change only "
                    + $"{string.Join(", ", mutableEntries)}.");
        }
    }

    private static string ValidateFilePath(string path, string[] frozenPaths)
    {
        string normalized = (path ?? string.Empty).Replace('\\', '/').Trim();

        if (normalized.Length == 0
            || normalized.StartsWith('/')
            || Path.IsPathRooted(normalized)
            || normalized.Split('/').Any(segment => segment is ".." or "." or ""))
        {
            throw new InvalidSnapshotException(
                message: $"The file '{path}' is outside the version.");
        }

        if (reservedFiles.Contains(normalized))
        {
            throw new InvalidSnapshotException(
                message: $"The file '{normalized}' is the version's own record; change the document by its entries.");
        }

        string? frozen = frozenPaths.FirstOrDefault(frozenPath =>
            normalized == frozenPath || normalized.StartsWith(frozenPath + "/", StringComparison.Ordinal));

        if (frozen is not null)
        {
            throw new InvalidSnapshotException(
                message: $"The file '{normalized}' is frozen: a frozen entry names '{frozen}'.");
        }

        return normalized;
    }

    private static void ValidateFileExists(string path, IDictionary<string, string> files)
    {
        if (files.ContainsKey(path) is false)
        {
            throw new InvalidSnapshotException(message: $"The file '{path}' does not exist in the version.");
        }
    }

    private static void ValidatePathEntries(JsonObject document, IDictionary<string, string> files)
    {
        foreach (string entry in pathEntries.Where(document.ContainsKey))
        {
            IEnumerable<string> paths = document[entry] switch
            {
                JsonObject knowledge when knowledge["path"] is JsonValue path
                    && path.TryGetValue(out string? text) => [text],
                JsonObject => [],
                JsonNode node => Strings(node),
                _ => []
            };

            foreach (string path in paths)
            {
                string normalized = path.Replace('\\', '/').TrimEnd('/');

                bool named = files.Keys.Any(file =>
                    file == normalized || file.StartsWith(normalized + "/", StringComparison.Ordinal));

                if (named is false)
                {
                    throw new InvalidSnapshotException(
                        message: $"The '{entry}' entry names '{path}', which is not a file or a folder of the version.");
                }
            }
        }
    }

    // A brain is chosen from the ones the host offered: the list is frozen, so a candidate can
    // neither add to it nor name a model outside it.
    private static void ValidateModel(JsonObject document)
    {
        if (document["models"] is not JsonArray models || document["model"] is not JsonNode model)
        {
            return;
        }

        string[] offered = [.. Strings(models)];
        string? chosen = Strings(model).FirstOrDefault();

        if (chosen is null || offered.Contains(chosen, StringComparer.Ordinal) is false)
        {
            throw new InvalidSnapshotException(
                message: $"The brain '{chosen ?? model.ToJsonString()}' was not offered: "
                    + $"the agent may choose {string.Join(", ", offered)}.");
        }
    }

    private static void ValidateCandidateDiffers(ImprovementVersion parent, ImprovementVersion candidate)
    {
        if (Identify(parent) == Identify(candidate))
        {
            throw new InvalidSnapshotException(message: "The change changes nothing.");
        }
    }

    private static JsonObject ParseDocument(string document)
    {
        try
        {
            return JsonNode.Parse(document ?? string.Empty) as JsonObject
                ?? throw new InvalidSnapshotException(message: "The agent document is not a JSON object.");
        }
        catch (JsonException jsonException)
        {
            throw new InvalidSnapshotException(
                message: $"The agent document is not JSON: {jsonException.Message}",
                innerException: jsonException);
        }
    }
}
