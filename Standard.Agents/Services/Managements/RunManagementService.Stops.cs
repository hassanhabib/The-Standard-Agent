// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Loggings;
using Standard.Agents.Models.Orchestrations.Effects;
using Xeptions;

namespace Standard.Agents.Services.Managements;

public partial class RunManagementService
{
    private const string WhatWasDonePrefix = "What was done: ";

    // What compensation left behind, as the caller is told it and as the record keeps it: the
    // outcomes are positional against the performed effects, newest first, because Direction
    // unwinds in reverse order (SPEC.md §4.9).
    private sealed record Unwinding(string Report, IReadOnlyList<CompensationOutcome> Outcomes)
    {
        public static readonly Unwinding None = new(string.Empty, []);
    }

    // A stop said in one piece (SPEC.md §4.10, v1.22): why the run stopped, what compensation
    // undid and what stood, then what was done — the changes the run performed that still stand.
    private static string StopResult(string stoppedBecause, string unwound, string whatWasDone) =>
        string.Join(
            " ",
            new[] { stoppedBecause, unwound, whatWasDone }
                .Where(part => string.IsNullOrEmpty(part) is false));

    // Whether this run changed anything: a performed effect that is not Safe. Read from the
    // record, never from the Brain — a run that wrote a file and lost its model afterwards still
    // wrote the file, and the run is what remembers that (SPEC.md §4.10).
    private static bool RunPerformedAChange() =>
        AgentRun.Current?.PerformedEffects.Any(effect => effect.RiskLevel is not RiskLevel.Safe)
            ?? false;

    // Each standing change once, as the tool and the scope it named, the name alone when it
    // named none — never the arguments and never the output, which may hold what the run was
    // protected from saying (SPEC.md §4.10, §4.9). After compensation only what stands is a
    // change the caller must know about: an effect that was undone changed nothing in the end.
    private static string WhatWasDone(Unwinding unwinding)
    {
        IReadOnlyList<PerformedEffect> performed = AgentRun.Current?.PerformedEffects ?? [];
        List<string> changes = [];

        for (int index = 0; index < performed.Count; index++)
        {
            PerformedEffect effect = performed[index];

            if (effect.RiskLevel is RiskLevel.Safe)
            {
                continue;
            }

            if (WasUndone(unwinding.Outcomes, performed.Count, index))
            {
                continue;
            }

            changes.Add(
                string.IsNullOrWhiteSpace(effect.Scope)
                    ? effect.ToolName
                    : $"{effect.ToolName} {effect.Scope}");
        }

        return changes.Count is 0
            ? string.Empty
            : $"{WhatWasDonePrefix}{string.Join("; ", changes)}.";
    }

    private static bool WasUndone(
        IReadOnlyList<CompensationOutcome> outcomes,
        int performedCount,
        int index)
    {
        int reversed = performedCount - 1 - index;

        return reversed >= 0 && reversed < outcomes.Count && outcomes[reversed].Undone;
    }

    // The failure a fault becomes when it ends a run that changed something (SPEC.md §4.10,
    // v1.22): the category every layer already chose, the code a caller switches on, and the
    // message the stop carries. The most specific sentence is the deepest one of the agent's own
    // ("the brain answered 503 Service Unavailable"), never a native exception's text.
    private static AgentFailure FaultedFailure(Exception mapped, string result)
    {
        AgentFailureCategory category = CategoryOf(mapped);

        string code = category is AgentFailureCategory.Dependency
            or AgentFailureCategory.DependencyValidation
                ? AgentFailureCodes.DependencyFailed
                : AgentFailureCodes.RunFailed;

        return new AgentFailure(category, code, result);
    }

    private static AgentFailureCategory CategoryOf(Exception mapped)
    {
        string name = mapped.GetType().Name;

        return name switch
        {
            _ when name.EndsWith("DependencyValidationException", StringComparison.Ordinal) =>
                AgentFailureCategory.DependencyValidation,

            _ when name.EndsWith("ValidationException", StringComparison.Ordinal) =>
                AgentFailureCategory.Validation,

            _ when name.EndsWith("DependencyException", StringComparison.Ordinal) =>
                AgentFailureCategory.Dependency,

            _ => AgentFailureCategory.Service
        };
    }

    private static string DeepestOwnMessageOf(Exception mapped)
    {
        string message = mapped is Xeption ? mapped.Message : "The run failed.";

        for (Exception? inner = mapped.InnerException; inner is Xeption; inner = inner.InnerException)
        {
            message = inner.Message;
        }

        return message;
    }
}
