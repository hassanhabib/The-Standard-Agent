// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Improvements;

/// <summary>
/// Whether the second improver is better at finding improvements than the first: it found a
/// verified fix the first did not, or found one too at less cost. Never part of the history.
/// </summary>
public sealed record TrialReport(
    TrialResult First,
    TrialResult Second)
{
    public bool SecondIsBetter =>
        (this.Second.FoundVerifiedFix && this.First.FoundVerifiedFix is false)
            || (this.Second.FoundVerifiedFix && this.First.FoundVerifiedFix
                && this.Second.Elapsed <= this.First.Elapsed
                && this.Second.Tokens <= this.First.Tokens
                && (this.Second.Elapsed < this.First.Elapsed || this.Second.Tokens < this.First.Tokens));
}
