// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents;

/// <summary>
/// The three natures of an agent, as what it may rewrite of itself (SPEC.md §4.17). They combine:
/// <c>Nature.Code | Nature.Data</c> opens both in one round.
/// </summary>
[Flags]
public enum Nature
{
    None = 0,

    /// <summary>What it has: its skills, how it improves, and its data files.</summary>
    Data = 1,

    /// <summary>What it does: the source of its own tools.</summary>
    Code = 2,

    /// <summary>What it thinks with: which of the brains it was offered it runs on.</summary>
    Brain = 4,

    /// <summary>Any of them, some or all.</summary>
    All = Data | Code | Brain
}
