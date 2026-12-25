// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Proposals;

namespace Standard.Agents;

/// <summary>One thing that happened while an agent improved itself, as it happened.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Version">The version it happened to.</param>
/// <param name="Text">It in words: a change, a decision's evidence, an answer.</param>
/// <param name="Nature">The natures a proposed change touches.</param>
/// <param name="Case">The case that ran, for <see cref="ImprovementStepKind.CaseRan"/>.</param>
/// <param name="Passed">Whether that case passed.</param>
/// <param name="Exam">Whether that case belongs to the exam.</param>
/// <param name="Change">The change itself, for <see cref="ImprovementStepKind.Proposed"/>.</param>
public sealed record ImprovementStep(
    ImprovementStepKind Kind,
    string Version,
    string Text,
    Nature Nature = Nature.None,
    string? Case = null,
    bool Passed = false,
    bool Exam = false,
    ProposalChange? Change = null);

/// <summary>What an <see cref="ImprovementStep"/> reports.</summary>
public enum ImprovementStepKind
{
    // A version ran one case.
    CaseRan,

    // The agent is thinking up its next change.
    Thinking,

    // The agent proposed a change to itself.
    Proposed,

    // The judge accepted the candidate: it is the next version.
    Promoted,

    // The judge turned the candidate down: the agent is back on the version before it.
    RolledBack,

    // The exam confirmed the last version, and the agent now runs it.
    Adopted,

    // The exam did not confirm the last version, and the agent stays on V1.
    Reverted
}
