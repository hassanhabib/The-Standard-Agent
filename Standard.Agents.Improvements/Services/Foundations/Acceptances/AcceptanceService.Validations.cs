// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Exceptions;

namespace Standard.Agents.Improvements.Services.Foundations.Acceptances;

public partial class AcceptanceService
{
    private static void ValidateDecision(Evaluation parent, Evaluation candidate, double threshold)
    {
        if (parent is null || candidate is null)
        {
            throw new InvalidAcceptanceException(message: "A decision needs the parent's evaluation and the candidate's.");
        }

        if (parent.Runs.Count < 2 || parent.Runs.Count != candidate.Runs.Count)
        {
            throw new InvalidAcceptanceException(
                message: $"The parent ran {parent.Runs.Count} times and the candidate {candidate.Runs.Count}: "
                    + "both run at least twice, the same number of times.");
        }

        bool sameCases = parent.Runs.Concat(candidate.Runs)
            .Select(run => string.Join("\n", run.Cases.Select(caseRun => caseRun.CaseName).Order(StringComparer.Ordinal)))
            .Distinct()
            .Count() == 1;

        if (sameCases is false)
        {
            throw new InvalidAcceptanceException(message: "The parent and the candidate were not run on the same cases.");
        }

        if (threshold <= 0 || threshold >= 1)
        {
            throw new InvalidAcceptanceException(
                message: $"The efficiency threshold is a fraction between 0 and 1; {threshold} was given.");
        }
    }
}
