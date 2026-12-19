// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Models.Proposals;

/// <summary>
/// What an improver is given (SPEC.md §4.16): the version to improve, the version doing the
/// improving (the same one, outside a trial), the experiment log so far, the development
/// evidence, and what it may not touch. Never a reserved case.
/// </summary>
public sealed record ProposalRequest(
    ImprovementVersion Parent,
    ImprovementVersion Improver,
    IReadOnlyList<AttemptRecord> Log,
    IReadOnlyList<CaseEvidence> Evidence,
    IReadOnlyList<string> MutableEntries);
