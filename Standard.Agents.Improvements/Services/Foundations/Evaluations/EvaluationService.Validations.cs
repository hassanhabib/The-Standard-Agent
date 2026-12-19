// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Foundations.Evaluations;

public partial class EvaluationService
{
    private static void ValidateEvaluation(
        ImprovementVersion version,
        IReadOnlyList<ImprovementCase> cases,
        int repetitions)
    {
        if (version is null)
        {
            throw new InvalidEvaluationException(message: "The version to evaluate is required.");
        }

        if (cases is null || cases.Count == 0)
        {
            throw new InvalidEvaluationException(message: "An evaluation needs at least one case.");
        }

        if (repetitions < 2)
        {
            throw new InvalidEvaluationException(
                message: $"An evaluation runs every case at least twice; {repetitions} was asked.");
        }

        foreach (ImprovementCase improvementCase in cases)
        {
            if (improvementCase is null
                || string.IsNullOrWhiteSpace(improvementCase.Name)
                || string.IsNullOrWhiteSpace(improvementCase.Prompt))
            {
                throw new InvalidEvaluationException(message: "Every case needs a name and a prompt.");
            }
        }

        string? duplicate = cases
            .GroupBy(improvementCase => improvementCase.Name, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1)?.Key;

        if (duplicate is not null)
        {
            throw new InvalidEvaluationException(message: $"The case '{duplicate}' appears twice.");
        }
    }

    private static void ValidateObservation(ImprovementCase improvementCase, CaseObservation observation)
    {
        if (observation is null || observation.Answer is null || observation.ToolCalls is null)
        {
            throw new InvalidEvaluationException(
                message: $"The evaluator returned nothing for the case '{improvementCase.Name}'.");
        }
    }
}
