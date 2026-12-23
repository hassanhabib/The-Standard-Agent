// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Proposals;

/// <summary>
/// What an improver proposes: one change, the development cases it should make pass, and what
/// result would disprove it (SPEC.md §4.16). Data: it is read, never executed.
/// </summary>
/// <param name="Description">The change, in a sentence.</param>
/// <param name="Prediction">What the change should do.</param>
/// <param name="PredictedCases">The development cases it should make pass.</param>
/// <param name="Falsifier">What result would disprove it.</param>
/// <param name="Change">The edits.</param>
/// <param name="Tokens">What proposing cost, as the improver's run counted it.</param>
public sealed record Proposal(
    string Description,
    string Prediction,
    IReadOnlyList<string> PredictedCases,
    string Falsifier,
    ProposalChange Change,
    int Tokens = 0);
