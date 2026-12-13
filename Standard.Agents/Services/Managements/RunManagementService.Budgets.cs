// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Coordinations.Agents;
using Standard.Agents.Models.Loggings;
using Standard.Agents.Models.Orchestrations.Agents;
using Standard.Agents.Models.Orchestrations.Effects;

namespace Standard.Agents.Services.Managements;

public partial class RunManagementService
{
    // Exhaustion and cancellation are reported distinguishably from a refusal. SPEC.md §4.10: a
    // caller that cannot tell "I will not" from "I ran out" cannot decide whether to retry, and
    // a cancelled run's result is not an answer.
    private const string CancelledMessage =
        "The request was cancelled before it completed.";

    private const string TokenBudgetMessage =
        "The token budget for this request was exhausted before it completed.";

    private const string CostBudgetMessage =
        "The cost budget for this request was exhausted before it completed.";

    private const string TimeBudgetMessage =
        "The time budget for this request was exhausted before it completed.";

    // Which kind of stop it was, as a code for the caller that switches on codes rather than
    // reading sentences (SPEC.md §3.6, v1.14). The message is the whole result the run carries, so
    // a caller reading either one is told the same thing.
    private AgentFailure? StoppedFailure(string stoppedBecause, string result)
    {
        if (stoppedBecause == CirclesMessage || stoppedBecause == CirclesAfterChangesMessage)
        {
            return new AgentFailure(AgentFailureCategory.Service, AgentFailureCodes.GoingInCircles, result);
        }

        return stoppedBecause switch
        {
            CancelledMessage =>
                new AgentFailure(AgentFailureCategory.Service, AgentFailureCodes.Cancelled, result),

            TokenBudgetMessage or CostBudgetMessage or TimeBudgetMessage =>
                new AgentFailure(AgentFailureCategory.Service, AgentFailureCodes.BudgetExhausted, result),

            _ => null
        };
    }

    // A run asking for an act the ledger has already answered, again and again (SPEC.md §4.10,
    // v1.14). Watched live, twice: a model asked for the same page of the same file eleven more
    // times with the note in front of it. Counts replays only: the act that ran, plus each time the
    // ledger answered the same ask since, so a read after an edit, which runs, is never counted.
    private bool IsGoingInCircles() =>
        (AgentRun.Current?.ReplaysOfLatestAsk ?? 0) + 1 >= this.identicalCallLimit;

    private string CirclesMessage =>
        $"{CirclesSentence}; nothing was delivered.";

    // The same stop after a change, where "nothing was delivered" would be false (SPEC.md §4.10,
    // v1.22); what was done follows it.
    private string CirclesAfterChangesMessage => $"{CirclesSentence}.";

    private string CirclesSentence =>
        $"I asked for the same thing {this.identicalCallLimit} times and stopped: the run was going "
            + "in circles, so it ended rather than spend the rest of its turns the same way";

    private bool IsBudgetExhausted(
        AgentSpend spend,
        DateTimeOffset startedOn,
        out string exhaustion)
    {
        exhaustion = string.Empty;

        if (this.budget is null || this.budget.IsBounded is false)
        {
            return false;
        }

        if (this.budget.MaxTokens is int maxTokens && spend.Tokens >= maxTokens)
        {
            exhaustion = TokenBudgetMessage;

            return true;
        }

        if (this.budget.MaxCostUsd is decimal maxCost
            && spend.CostUsd(this.budget.CostPerThousandTokens) >= maxCost)
        {
            exhaustion = CostBudgetMessage;

            return true;
        }

        TimeSpan elapsed = this.timeBroker.GetCurrentDateTimeOffset() - startedOn;

        if (this.budget.MaxWallClock is TimeSpan maxWallClock && elapsed >= maxWallClock)
        {
            exhaustion = TimeBudgetMessage;

            return true;
        }

        return false;
    }

    // A run that stopped without delivering an answer may have left effects behind. Compensation
    // (SPEC.md §4.9) asks Direction to unwind them, and the caller is told what stood — reporting
    // a run cleanly unwound when it was not is worse than never offering compensation at all.
    private async ValueTask<Unwinding> UnwindAsync()
    {
        if (this.compensateOnFailure is false)
        {
            return Unwinding.None;
        }

        IReadOnlyList<CompensationOutcome> outcomes =
            await this.directionCoordinationService.CompensateRunAsync() ?? [];

        if (outcomes.Count is 0)
        {
            return Unwinding.None;
        }

        int undoneCount = outcomes.Count(outcome => outcome.Undone);
        string report = $"Unwound {undoneCount} of {outcomes.Count} effects.";

        string[] standing =
            [.. outcomes.Where(outcome => outcome.Undone is false).Select(outcome => outcome.Detail)];

        await this.loggingBroker.LogOutcomeAsync($"compensated: {report}");

        return new Unwinding(
            standing.Length is 0 ? report : $"{report} {string.Join(" ", standing)}",
            outcomes);
    }
}
