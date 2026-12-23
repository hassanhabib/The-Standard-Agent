// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Evaluations;

namespace Standard.Agents.Improvements.Models.Attempts;

/// <summary>
/// One row of the experiment log (SPEC.md §4.16): every attempt appends one, refused, rejected
/// and inconclusive ones included.
/// </summary>
public sealed record AttemptRecord(
    int Number,
    string Parent,
    string Change,
    string Prediction,
    AttemptDecision Decision,
    string Evidence,
    Evaluation? Evaluation,
    string? Accepted,
    DateTimeOffset StartedAt,
    TimeSpan Elapsed,
    int ProposalTokens);
