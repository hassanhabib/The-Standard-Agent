// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Improvements;

/// <summary>
/// The run's own limits (SPEC.md §4.16). Outside every version: no candidate can reach them.
/// The defaults are the reference values.
/// </summary>
public sealed record ImprovementLimits
{
    /// <summary>How many times each version runs the cases. At least 2.</summary>
    public int Repetitions { get; init; } = 2;

    /// <summary>One attempt's bound, evaluation included; past it the attempt is inconclusive.</summary>
    public TimeSpan AttemptTimeout { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>The run stops once this version is accepted: 4 stops at V4.</summary>
    public int MaxVersion { get; init; } = 4;

    /// <summary>The run stops after this many attempts.</summary>
    public int MaxAttempts { get; init; } = 6;

    /// <summary>The run stops after this many attempts in a row without acceptance.</summary>
    public int MaxConsecutiveWithoutAcceptance { get; init; } = 3;

    /// <summary>How much cheaper, as a fraction, a candidate must be to win on efficiency.</summary>
    public double EfficiencyThreshold { get; init; } = 0.10;
}
