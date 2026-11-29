// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Loggings;
using Standard.Agents.Models.Orchestrations.Agents;

namespace Standard.Agents.Services.Coordinations.Direction;

// Signals at the perimeter (SPEC.md §4.14.2). Direction is where an act starts, returns, or is
// refused, and the only place that knows which; it says so on the run's stream at that moment.
// Observability only: nothing here changes a verdict, an observation or a result.
public partial class DirectionCoordinationService
{
    // Why an act was not allowed to run, in the signal's closed vocabulary: a policy refused it
    // (the policy broker, or a permission mode that refuses what nothing permitted).
    private const string PolicyDenial = "policy";

    // The turn did not offer it, and the offering binds (SPEC.md §4.15, enforced).
    private const string SelectionDenial = "selection";

    // The perimeter held it back: its authority refused it, another run holds it, or an earlier
    // attempt must be reconciled first (SPEC.md §4.9).
    private const string PerimeterDenial = "perimeter";

    private static ValueTask SignalDeniedAsync(AgentContext context, string reason) =>
        SignalAsync(
            $"tool denied: {context.DirectionType} ({reason})",
            AgentSignalKind.ToolDenied,
            context,
            reason);

    private static ValueTask SignalStartedAsync(AgentContext context) =>
        SignalAsync($"tool started: {context.DirectionType}", AgentSignalKind.ToolStarted, context);

    private static ValueTask SignalCompletedAsync(AgentContext context) =>
        SignalAsync(
            $"tool completed: {context.DirectionType}", AgentSignalKind.ToolCompleted, context);

    private static ValueTask SignalAsync(
        string description,
        AgentSignalKind kind,
        AgentContext context,
        string? reason = null) =>
        AgentRun.Current?.SignalAsync(
            description,
            new AgentSignal(
                kind,
                [context.DirectionType],
                CallId: string.IsNullOrEmpty(context.ToolCallId) ? null : context.ToolCallId,
                Reason: reason))
            ?? ValueTask.CompletedTask;
}
