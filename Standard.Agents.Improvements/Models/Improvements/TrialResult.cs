// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Attempts;

namespace Standard.Agents.Improvements.Models.Improvements;

/// <summary>One improver's attempt in a trial: whether it found a verified fix, and its cost.</summary>
public sealed record TrialResult(
    string Improver,
    AttemptDecision Decision,
    string Evidence,
    TimeSpan Elapsed,
    int Tokens)
{
    public bool FoundVerifiedFix => this.Decision == AttemptDecision.Accepted;
}
