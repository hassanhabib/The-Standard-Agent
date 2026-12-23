// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Diagnostics;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Models.Clients.Agents;

namespace Standard.Agents.Improvements.Brokers.Evaluations;

// One case run on the streamed door, read from what the loop already says: tokens from the
// usage event (§4.14.1), acts from the signals (§4.14.2).
internal static class AgentObserver
{
    public static async ValueTask<CaseObservation> ObserveAsync(
        StandardAgent agent,
        string prompt,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        AgentRunStream stream = agent.RunStreamAsync(prompt, cancellationToken);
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
