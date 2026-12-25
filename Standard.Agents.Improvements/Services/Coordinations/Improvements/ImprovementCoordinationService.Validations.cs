// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Improvements;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Coordinations.Improvements;

public partial class ImprovementCoordinationService
{
    private static void ValidateRun(ImprovementRun run)
    {
        if (run is null || run.First is null)
        {
            throw new InvalidImprovementCoordinationException(message: "An improvement run starts from a version.");
        }

        if (run.DevelopmentCases is null || run.DevelopmentCases.Count == 0)
        {
            throw new InvalidImprovementCoordinationException(
                message: "An improvement run needs development cases: without them nothing can be decided.");
        }

        string? overlap = run.DevelopmentCases
            .Select(improvementCase => improvementCase.Name)
            .Intersect((run.ReservedCases ?? []).Select(improvementCase => improvementCase.Name), StringComparer.Ordinal)
            .FirstOrDefault();

        if (overlap is not null)
        {
            throw new InvalidImprovementCoordinationException(
                message: $"The case '{overlap}' is both a development case and a reserved one; "
                    + "a reserved case is never shown to the improver.");
        }

        ValidateLimits(run.Limits);
        ValidateMutableEntries(run.MutableEntries);

        foreach (IReadOnlyList<string> round in run.Rounds ?? [])
        {
            ValidateMutableEntries(round);
        }
    }

    private static void ValidateTrial(TrialRequest request)
    {
        if (request is null || request.Parent is null
            || request.FirstImprover is null || request.SecondImprover is null)
        {
            throw new InvalidImprovementCoordinationException(
                message: "A trial needs a parent and two improvers.");
        }

        if (request.Cases is null || request.Cases.Count == 0)
        {
            throw new InvalidImprovementCoordinationException(message: "A trial needs the cases its failure comes from.");
        }

        ValidateLimits(request.Limits);
        ValidateMutableEntries(request.MutableEntries);
    }

    private static void ValidateLimits(ImprovementLimits limits)
    {
        if (limits is null)
        {
            throw new InvalidImprovementCoordinationException(message: "The run's limits are required.");
        }

        (bool holds, string problem)[] rules =
        [
            (limits.Repetitions >= 2, $"every version runs at least twice; {limits.Repetitions} was given"),
            (limits.AttemptTimeout > TimeSpan.Zero, "an attempt needs a time bound"),
            (limits.MaxVersion >= 2, $"the maximum version is at least V2; V{limits.MaxVersion} was given"),
            (limits.MaxAttempts >= 1, "a run makes at least one attempt"),
            (limits.MaxConsecutiveWithoutAcceptance >= 1, "the consecutive bound is at least one attempt"),
            (limits.EfficiencyThreshold > 0 && limits.EfficiencyThreshold < 1,
                $"the efficiency threshold is a fraction between 0 and 1; {limits.EfficiencyThreshold} was given")
        ];

        foreach ((bool holds, string problem) in rules)
        {
            if (holds is false)
            {
                throw new InvalidImprovementCoordinationException(message: $"Invalid limits: {problem}.");
            }
        }
    }

    private static void ValidateMutableEntries(IReadOnlyList<string> mutableEntries)
    {
        string? widened = (mutableEntries ?? [])
            .FirstOrDefault(entry => VersionSurface.OpenableEntries.Contains(entry) is false);

        if (widened is not null)
        {
            throw new InvalidImprovementCoordinationException(
                message: $"The '{widened}' entry cannot be opened to change: only "
                    + $"{string.Join(", ", VersionSurface.OpenableEntries)} can be.");
        }
    }
}
