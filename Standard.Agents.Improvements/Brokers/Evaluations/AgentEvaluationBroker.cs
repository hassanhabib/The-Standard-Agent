// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Models.Clients.Agents;

namespace Standard.Agents.Improvements.Brokers.Evaluations;

// The built-in evaluator: every case runs on a FRESH agent composed from the version's snapshot,
// in its own folder, so no case sees what another case or another version left behind (SPEC.md
// §4.16). It runs the streamed door and reads what the loop already says: tokens from the usage
// event (§4.14.1), acts from the signals (§4.14.2). Host code (tools) is composed on top, the
// same way it is beside a document (§4.8).
public sealed class AgentEvaluationBroker : IEvaluationBroker
{
    private readonly Func<StandardAgent, StandardAgent> compose;

    public AgentEvaluationBroker(Func<StandardAgent, StandardAgent>? compose = null) =>
        this.compose = compose ?? (agent => agent);

    public async ValueTask<CaseObservation> RunCaseAsync(
        ImprovementVersion version,
        ImprovementCase improvementCase,
        CancellationToken cancellationToken)
    {
        using var materialized = MaterializedVersion.Create(version);
        StandardAgent agent = this.compose(StandardAgent.FromJson(materialized.Document));

        return await AgentObserver.ObserveAsync(agent, improvementCase.Prompt, cancellationToken);
    }
}
