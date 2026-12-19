// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Models.Improvements;

/// <summary>Everything one improvement run starts from.</summary>
public sealed record ImprovementRun(
    ImprovementVersion First,
    IReadOnlyList<ImprovementCase> DevelopmentCases,
    IReadOnlyList<ImprovementCase> ReservedCases,
    ImprovementLimits Limits,
    IReadOnlyList<string> MutableEntries);
