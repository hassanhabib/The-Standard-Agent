// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Evaluations;

// The evaluator for an agent that improves itself (SPEC.md §4.16): the agent itself runs the
// case, on the version's skill folders and without its memory, so no case leaves anything
// behind for the next. Its brain, tools, guardians and limits are its own and stay as they are.
// Its own folders and memory are put back after every case, whatever the case did.
internal sealed class SelfEvaluationBroker : IEvaluationBroker
{
    private readonly StandardAgent agent;
    private readonly SemaphoreSlim gate = new(1, 1);

    public SelfEvaluationBroker(StandardAgent agent) =>
        this.agent = agent;

    public async ValueTask<CaseObservation> RunCaseAsync(
        ImprovementVersion version,
        ImprovementCase improvementCase,
        CancellationToken cancellationToken)
    {
        await this.gate.WaitAsync(cancellationToken);

        IReadOnlyList<string> ownFolders = this.agent.SkillFolders;
        bool ownMemoryDisabled = this.agent.MemoryDisabled;

        try
        {
            using var materialized = MaterializedVersion.Create(version);
            this.agent.ReplaceSkillFolders(SelfVersion.Folders(version, materialized.Root), memoryDisabled: true);

            return await AgentObserver.ObserveAsync(this.agent, improvementCase.Prompt, cancellationToken);
        }
        finally
        {
            this.agent.ReplaceSkillFolders(ownFolders, ownMemoryDisabled);
            this.gate.Release();
        }
    }
}
