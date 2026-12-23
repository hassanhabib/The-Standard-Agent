// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Orchestrations.Assessments;

public interface IAssessmentOrchestrationService
{
    ValueTask<Evaluation> EvaluateVersionAsync(
        ImprovementVersion version,
        IReadOnlyList<ImprovementCase> cases,
        int repetitions,
        CancellationToken cancellationToken);

    ValueTask<Assessment> AssessCandidateAsync(
        Evaluation parent,
        ImprovementVersion candidate,
        IReadOnlyList<ImprovementCase> cases,
        int repetitions,
        double efficiencyThreshold,
        CancellationToken cancellationToken);
}
