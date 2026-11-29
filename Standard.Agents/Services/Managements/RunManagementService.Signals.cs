// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Orchestrations.Agents;

namespace Standard.Agents.Services.Managements;

// Signals (SPEC.md §4.14.2): the loop's decisions as data, on the status events that voice them.
// A signal is observability and nothing else: it rides the stream beside the prose, never enters
// the result, the observations or the session, and changes nothing the loop does.
public partial class RunManagementService
{
    private static AgentStreamEvent Signalled(string description, AgentSignal signal) =>
        new(AgentStreamEventType.Status, description)
        {
            Signal = signal
        };

    // The id the model minted for the call, or nothing on the text protocol, where no call has
    // one: a consumer pairs a start with its completion by it, and an empty id pairs nothing.
    private static string? CallIdOf(AgentContext context) =>
        string.IsNullOrEmpty(context.ToolCallId) ? null : context.ToolCallId;

    private static AgentSignal ApprovalRequired(AgentContext context) =>
        new(
            AgentSignalKind.ApprovalRequired,
            [context.PendingEffect?.ToolName ?? context.DirectionType],
            CallId: CallIdOf(context));

    // Which bound stopped the run, or nothing for a stop that was not a budget's: a cancelled
    // run or one going in circles stopped for its own reason, and says so in its failure code.
    private static AgentSignal? BudgetExceeded(string stoppedBecause) =>
        stoppedBecause switch
        {
            TokenBudgetMessage => new(AgentSignalKind.BudgetExceeded, ["tokens"]),
            CostBudgetMessage => new(AgentSignalKind.BudgetExceeded, ["cost"]),
            TimeBudgetMessage => new(AgentSignalKind.BudgetExceeded, ["time"]),
            _ => null
        };

    // An agent that describes no tool and selects none has nothing to offer, and saying so every
    // turn would be noise. Under selection an empty offering is a decision, and it is said.
    private AgentSignal? ToolsOffered(IReadOnlyList<string> offeredToolNames) =>
        offeredToolNames.Count > 0 || this.toolSelector is not null
            ? new AgentSignal(AgentSignalKind.ToolsOffered, offeredToolNames)
            : null;

    private static string ToolsOfferedDescription(IReadOnlyList<string> offeredToolNames) =>
        offeredToolNames.Count > 0
            ? $"tools offered: {string.Join(", ", offeredToolNames)}"
            : "tools offered: none";
}
