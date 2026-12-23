// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Foundations.Evaluations;

public interface IEvaluationService
{
    ValueTask<Evaluation> EvaluateVersionAsync(
        ImprovementVersion version,
        IReadOnlyList<ImprovementCase> cases,
        int repetitions,
        CancellationToken cancellationToken);
}
