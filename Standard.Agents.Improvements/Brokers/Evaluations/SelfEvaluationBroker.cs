// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Evaluations;

// The evaluator for an agent that improves itself (SPEC.md §4.16, §4.17): the agent itself runs the
// case, in the version's shape and without its memory, so no case leaves anything behind for the
// next. Its guardians, the host's tools and its limits are its own and stay as they are. Its own
// shape is put back after every case, whatever the case did.
internal sealed class SelfEvaluationBroker : IEvaluationBroker
{
    private readonly StandardAgent agent;
    private readonly SelfComposer composer;
    private readonly SemaphoreSlim gate = new(1, 1);

    public SelfEvaluationBroker(StandardAgent agent, SelfComposer composer)
    {
        this.agent = agent;
        this.composer = composer;
    }

    public async ValueTask<CaseObservation> RunCaseAsync(
        ImprovementVersion version,
        ImprovementCase improvementCase,
        CancellationToken cancellationToken)
    {
        await this.gate.WaitAsync(cancellationToken);
        AgentShape ownShape = this.agent.Shape;

        try
        {
            using var materialized = MaterializedVersion.Create(version);

            this.agent.Reshape(await this.composer.ShapeAsync(
                version, materialized.Root, memoryDisabled: true, cancellationToken));

            return await AgentObserver.ObserveAsync(this.agent, improvementCase.Prompt, cancellationToken);
        }
        finally
        {
            this.agent.Reshape(ownShape);
            this.gate.Release();
        }
    }
}
