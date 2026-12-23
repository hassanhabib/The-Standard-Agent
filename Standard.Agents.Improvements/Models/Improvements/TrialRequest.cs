// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Models.Improvements;

/// <summary>
/// The recursive test (SPEC.md §4.16): two improvers, the same parent, the same fresh failure,
/// the same limits, in separate copies.
/// </summary>
public sealed record TrialRequest(
    ImprovementVersion Parent,
    ImprovementVersion FirstImprover,
    ImprovementVersion SecondImprover,
    IReadOnlyList<ImprovementCase> Cases,
    ImprovementLimits Limits,
    IReadOnlyList<string> MutableEntries);
