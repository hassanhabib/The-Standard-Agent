// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Brokers.Snapshots;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Foundations.Snapshots;

// Versions as data (SPEC.md §4.16): saved with an identity, retrieved and checked against it, and
// derived from a parent by a change that may touch only what is not frozen.
public partial class SnapshotService : ISnapshotService
{
    // Entries whose value names a file or a folder: a candidate that points one outside the
    // version would read files no version carries.
    private static readonly string[] pathEntries = ["skills", "knowledge", "consumption", "code", "data"];

    private readonly ISnapshotBroker snapshotBroker;
    private readonly ILoggingBroker loggingBroker;

    public SnapshotService(ISnapshotBroker snapshotBroker, ILoggingBroker loggingBroker)
    {
        this.snapshotBroker = snapshotBroker;
        this.loggingBroker = loggingBroker;
    }

    public ValueTask<ImprovementVersion> SaveVersionAsync(ImprovementVersion version) =>
        TryCatch(async () =>
        {
            ValidateVersion(version);
            ImprovementVersion identified = version with { Identity = Identify(version) };
            await this.snapshotBroker.WriteVersionAsync(identified);

            return identified;
        });

    public ValueTask<ImprovementVersion> RetrieveVersionAsync(string name) =>
        TryCatch(async () =>
        {
            ValidateName(name);
            ImprovementVersion? version = await this.snapshotBroker.ReadVersionAsync(name);
            ValidateRetrieved(name, version);

            return version!;
        });

    public ValueTask<ImprovementVersion> DeriveVersionAsync(
        ImprovementVersion parent,
        ProposalChange change,
        string name,
        IReadOnlyList<string> mutableEntries) =>
        TryCatch(async () =>
        {
            ValidateVersion(parent);
            ValidateName(name);
            ValidateMutableEntries(mutableEntries);
            ValidateChangeIsNotEmpty(change);

            JsonObject document = ParseDocument(parent.Document);
            string[] frozenPaths = FrozenPaths(document, mutableEntries);

            foreach ((string entry, JsonNode? value) in change.SetEntries ?? new Dictionary<string, JsonNode?>())
            {
                ValidateEntryIsMutable(entry, mutableEntries);
                document[entry] = value?.DeepClone();
            }

            foreach (string entry in change.RemoveEntries ?? [])
            {
                ValidateEntryIsMutable(entry, mutableEntries);
                document.Remove(entry);
            }

            var files = new SortedDictionary<string, string>(
                parent.Files.ToDictionary(pair => pair.Key, pair => pair.Value),
                StringComparer.Ordinal);

            foreach ((string path, string content) in change.WriteFiles ?? new Dictionary<string, string>())
            {
                string normalized = ValidateFilePath(path, frozenPaths);
                files[normalized] = content;
            }

            foreach (string path in change.DeleteFiles ?? [])
            {
                string normalized = ValidateFilePath(path, frozenPaths);
                ValidateFileExists(normalized, files);
                files.Remove(normalized);
            }

            ValidatePathEntries(document, files);
            ValidateModel(document);

            var candidate = new ImprovementVersion(name, parent.Name, document.ToJsonString(), files);
            ValidateCandidateDiffers(parent, candidate);

            return candidate with { Identity = Identify(candidate) };
        });

    // A hash over the document, as parsed and written back so whitespace does not make two agents
    // of one, and every file in path order.
    public static string Identify(ImprovementVersion version)
    {
        var builder = new StringBuilder();
        builder.Append(ParseDocument(version.Document).ToJsonString());

        foreach ((string path, string content) in version.Files.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            builder.Append('\n').Append(path).Append('\n').Append(content.Length).Append('\n').Append(content);
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));

        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    // A frozen entry that names a file freezes the file: every string a frozen entry holds that
    // names a file or a folder of the version.
    private static string[] FrozenPaths(JsonObject document, IReadOnlyList<string> mutableEntries) =>
        [.. document
            .Where(pair => mutableEntries.Contains(pair.Key) is false)
            .SelectMany(pair => Strings(pair.Value))
            .Select(text => text.Replace('\\', '/').TrimEnd('/'))
            .Where(text => text.Length > 0)];

    private static IEnumerable<string> Strings(JsonNode? node) =>
        node switch
        {
            JsonObject jsonObject => jsonObject.SelectMany(pair => Strings(pair.Value)),
            JsonArray jsonArray => jsonArray.SelectMany(Strings),
            JsonValue value when value.TryGetValue(out string? text) => [text],
            _ => []
        };
}
