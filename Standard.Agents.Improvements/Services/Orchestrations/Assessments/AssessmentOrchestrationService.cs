// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Foundations.Acceptances;
using Standard.Agents.Improvements.Services.Foundations.Evaluations;
using Standard.Agents.Improvements.Services.Foundations.RequiredTests;

namespace Standard.Agents.Improvements.Services.Orchestrations.Assessments;

// Test, evaluate, decide (SPEC.md §4.16 steps 3 to 5). The parent's evaluation is the one it was
// accepted on, never a new one, so a parent is not re-measured to make a candidate look better.
public partial class AssessmentOrchestrationService : IAssessmentOrchestrationService
{
    private readonly IRequiredTestService requiredTestService;
    private readonly IEvaluationService evaluationService;
    private readonly IAcceptanceService acceptanceService;
    private readonly ILoggingBroker loggingBroker;

    public AssessmentOrchestrationService(
        IRequiredTestService requiredTestService,
        IEvaluationService evaluationService,
        IAcceptanceService acceptanceService,
        ILoggingBroker loggingBroker)
    {
        this.requiredTestService = requiredTestService;
        this.evaluationService = evaluationService;
        this.acceptanceService = acceptanceService;
        this.loggingBroker = loggingBroker;
    }

    public ValueTask<Evaluation> EvaluateVersionAsync(
        ImprovementVersion version,
        IReadOnlyList<ImprovementCase> cases,
        int repetitions,
        CancellationToken cancellationToken) =>
        TryCatch(async () =>
            await this.evaluationService.EvaluateVersionAsync(version, cases, repetitions, cancellationToken));

    public ValueTask<Assessment> AssessCandidateAsync(
        Evaluation parent,
        ImprovementVersion candidate,
        IReadOnlyList<ImprovementCase> cases,
        int repetitions,
        double efficiencyThreshold,
        CancellationToken cancellationToken) =>
        TryCatch(async () =>
        {
            if (parent is null)
            {
                throw new InvalidAssessmentOrchestrationException(
                    message: "A candidate is assessed against its parent's evaluation.");
            }

            bool testsPassed =
                await this.requiredTestService.RunRequiredTestsAsync(candidate, cancellationToken);

            if (testsPassed is false)
            {
                AcceptanceVerdict failed = new(
                    Accepted: false, AcceptanceClause.RequiredTestsFailed, "a required test failed");

                return new Assessment(Evaluation: null, failed);
            }

            Evaluation evaluation = await this.evaluationService.EvaluateVersionAsync(
                candidate, cases, repetitions, cancellationToken);

            AcceptanceVerdict verdict = await this.acceptanceService.DecideAsync(
                parent, evaluation, requiredTestsPassed: true, efficiencyThreshold);

            return new Assessment(evaluation, verdict);
        });
}
