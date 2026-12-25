// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Brokers.Evaluations;
using Standard.Agents.Improvements.Brokers.Proposals;
using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Foundations.Evaluations;

namespace Standard.Agents.Improvements.Models.Steps;

// Tells the host what the improvement is doing as it does it, by standing in front of the
// evaluator and the improver. It reports; what either returns passes through unchanged.
internal sealed class StepReporter(
    IEvaluationBroker evaluationBroker,
    IProposalBroker proposalBroker,
    IReadOnlyCollection<string> examCases,
    Action<ImprovementStep> report) : IEvaluationBroker, IProposalBroker
{
    public async ValueTask<CaseObservation> RunCaseAsync(
        ImprovementVersion version,
        ImprovementCase improvementCase,
        CancellationToken cancellationToken)
    {
        CaseObservation observation =
            await evaluationBroker.RunCaseAsync(version, improvementCase, cancellationToken);

        report(new ImprovementStep(
            ImprovementStepKind.CaseRan,
            version.Name,
            observation.Answer,
            Case: improvementCase.Name,
            Passed: EvaluationService.Passed(improvementCase, observation),
            Exam: examCases.Contains(improvementCase.Name)));

        return observation;
    }

    public async ValueTask<Proposal> ProposeAsync(ProposalRequest request, CancellationToken cancellationToken)
    {
        report(new ImprovementStep(
            ImprovementStepKind.Thinking,
            request.Improver.Name,
            $"{request.Evidence.Count} practice cases to fix"));

        Proposal proposal = await proposalBroker.ProposeAsync(request, cancellationToken);

        report(new ImprovementStep(
            ImprovementStepKind.Proposed,
            request.Parent.Name,
            proposal.Description,
            SelfVersion.NaturesOf(proposal.Change),
            Change: proposal.Change));

        return proposal;
    }
}
