// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Diagnostics;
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
        var stopwatch = Stopwatch.StartNew();
        AgentRunStream stream = agent.RunStreamAsync(improvementCase.Prompt, cancellationToken);
        int tokens = 0;
        int failedCalls = 0;
        List<string> toolCalls = [];

        await foreach (AgentStreamEvent streamEvent in stream.WithCancellation(cancellationToken))
        {
            if (streamEvent.Usage is not null)
            {
                tokens = streamEvent.Usage.TotalTokens;
            }

            switch (streamEvent.Signal?.Kind)
            {
                case AgentSignalKind.ToolStarted:
                    toolCalls.AddRange(streamEvent.Signal.Subjects);

                    break;

                case AgentSignalKind.ToolDenied or AgentSignalKind.ApprovalRequired:
                    failedCalls += Math.Max(1, streamEvent.Signal.Subjects.Count);

                    break;
            }
        }

        stopwatch.Stop();

        return new CaseObservation(
            stream.Outcome.Result,
            stream.Outcome.Status,
            stopwatch.Elapsed,
            tokens,
            toolCalls,
            failedCalls);
    }
}
