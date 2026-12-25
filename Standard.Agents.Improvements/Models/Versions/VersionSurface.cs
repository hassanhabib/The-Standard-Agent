// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Versions;

/// <summary>What a candidate may change, and so what is frozen (SPEC.md §4.16).</summary>
public static class VersionSurface
{
    /// <summary>
    /// The only document entries a candidate may change. Everything else is frozen: the brain and
    /// its inference settings, the guardians, the perimeter, the limits, observation, the agent's
    /// name, and any entry a later version of the document adds, because an entry nobody decided
    /// to open is closed. A host may narrow this list and never widen it.
    /// </summary>
    public static readonly IReadOnlyList<string> MutableEntries =
        ["description", "skills", "knowledge", "consumption", "citeKnowledge"];

    /// <summary>
    /// What a host may open beyond those, when it gives the agent its own code, its data and a
    /// choice of brains (SPEC.md §4.17). Never open unless the host opens it. <c>model</c> can
    /// only be set to a model the frozen <c>models</c> entry lists.
    /// </summary>
    public static readonly IReadOnlyList<string> OpenableEntries =
        [.. MutableEntries, "code", "data", "model"];
}
