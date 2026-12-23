// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json.Nodes;

namespace Standard.Agents.Improvements.Models.Proposals;

/// <summary>
/// The change a proposal makes to its parent: document entries set or removed, files written or
/// deleted. Applied by derivation, which refuses anything frozen (SPEC.md §4.16).
/// </summary>
public sealed record ProposalChange(
    IReadOnlyDictionary<string, JsonNode?>? SetEntries = null,
    IReadOnlyList<string>? RemoveEntries = null,
    IReadOnlyDictionary<string, string>? WriteFiles = null,
    IReadOnlyList<string>? DeleteFiles = null)
{
    public bool IsEmpty =>
        (this.SetEntries?.Count ?? 0) == 0
            && (this.RemoveEntries?.Count ?? 0) == 0
            && (this.WriteFiles?.Count ?? 0) == 0
            && (this.DeleteFiles?.Count ?? 0) == 0;
}
