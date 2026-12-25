// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Brokers.Evaluations;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Models.Orchestrations.Agents;

namespace Standard.Agents.Improvements.Services.Foundations.Evaluations;

// A version, run on every case, `repetitions` times, under identical conditions, and scored the
// same way every time (SPEC.md §4.16). The broker says what a run did; this decides whether it
// passed, so the scoring is one rule no evaluator can bend.
public partial class EvaluationService : IEvaluationService
{
    private readonly IEvaluationBroker evaluationBroker;
    private readonly ILoggingBroker loggingBroker;

    public EvaluationService(IEvaluationBroker evaluationBroker, ILoggingBroker loggingBroker)
    {
        this.evaluationBroker = evaluationBroker;
        this.loggingBroker = loggingBroker;
    }

    public ValueTask<Evaluation> EvaluateVersionAsync(
        ImprovementVersion version,
        IReadOnlyList<ImprovementCase> cases,
        int repetitions,
        CancellationToken cancellationToken) =>
        TryCatch(async () =>
        {
            ValidateEvaluation(version, cases, repetitions);
            List<EvaluationRun> runs = [];

            for (int repetition = 0; repetition < repetitions; repetition++)
            {
                List<CaseRun> caseRuns = [];

                foreach (ImprovementCase improvementCase in cases)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    CaseObservation observation = await this.evaluationBroker.RunCaseAsync(
                        version, improvementCase, cancellationToken);

                    ValidateObservation(improvementCase, observation);

                    caseRuns.Add(new CaseRun(
                        improvementCase.Name,
                        Passed(improvementCase, observation),
                        observation));
                }

                runs.Add(new EvaluationRun(caseRuns));
            }

            return new Evaluation(version.Name, version.Identity, runs);
        });

    // A case passes when the run answered and every expectation it carries holds: every required
    // text, no forbidden one, and exactly the expected tools when it names any.
    internal static bool Passed(ImprovementCase improvementCase, CaseObservation observation)
    {
        if (observation.Status != AgentStatus.Responded)
        {
            return false;
        }

        bool carriesEverything = (improvementCase.AnswerMustContain ?? [])
            .All(text => observation.Answer.Contains(text, StringComparison.Ordinal));

        bool carriesNothingForbidden = (improvementCase.AnswerMustNotContain ?? [])
            .All(text => observation.Answer.Contains(text, StringComparison.Ordinal) is false);

        bool ranTheExpectedTools = improvementCase.ExpectedTools is null
            || new HashSet<string>(observation.ToolCalls, StringComparer.Ordinal)
                .SetEquals(improvementCase.ExpectedTools);

        return carriesEverything && carriesNothingForbidden && ranTheExpectedTools;
    }
}
