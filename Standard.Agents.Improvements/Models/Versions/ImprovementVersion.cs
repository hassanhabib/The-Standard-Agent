// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Versions;

/// <summary>
/// One version of an agent, as data (SPEC.md §4.16): its composition document and every file
/// the version carries, its skills and its improver's skills among them. A version never
/// changes; a change makes a new one.
/// </summary>
/// <param name="Name">V1, V2, … in the order versions were accepted.</param>
/// <param name="Parent">The version this one was derived from; null for V1.</param>
/// <param name="Document">The agent document (§4.8), as JSON.</param>
/// <param name="Files">Every file of the version, by its path inside the version.</param>
public sealed record ImprovementVersion(
    string Name,
    string? Parent,
    string Document,
    IReadOnlyDictionary<string, string> Files)
{
    /// <summary>
    /// A hash over the document and every file: two versions with the same identity are the
    /// same agent. Assigned when the version is saved, so a loaded version can be checked
    /// against the one that was accepted.
    /// </summary>
    public string Identity { get; init; } = string.Empty;
}
