// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Models.Improvements;

/// <summary>
/// What an improvement run returns (SPEC.md §4.16): every accepted version, the log, the final
/// comparison, the time between accepted versions, and why it stopped. It deploys nothing.
/// </summary>
public sealed record ImprovementReport(
    IReadOnlyList<ImprovementVersion> Versions,
    IReadOnlyList<AttemptRecord> Log,
    Evaluation? Baseline,
    FinalComparison? FinalComparison,
    IReadOnlyList<TimeSpan> TimeBetweenVersions,
    ImprovementStopReason StopReason,
    string? Blocker = null)
{
    /// <summary>The version a host should run: the last accepted one, or V1 when unconfirmed.</summary>
    public ImprovementVersion Recommended =>
        this.FinalComparison is { Confirmed: true }
            ? this.Versions[^1]
            : this.Versions[0];
}
