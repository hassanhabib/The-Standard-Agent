// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Approvals;
using Standard.Agents.Models.Brokers.Effects;
using Standard.Agents.Models.Loggings;
using Standard.Agents.Models.Orchestrations.Agents;
using Standard.Agents.Models.Orchestrations.Effects;

namespace Standard.Agents.Services.Coordinations.Direction;

// The perimeter (SPEC.md §4.9). Direction already owned the boundary; this is enforcement at
// it, in the order the spec fixes and forbids reordering:
//
//   authorize → record the intent → approve → execute at most once → record the outcome
//
// The order is the control. Authorizing after execution audits a fait accompli; recording the
// intent after execution loses the effects that crashed mid-flight; and approving after
// execution is not approval at all.
public partial class DirectionCoordinationService
{
    private async ValueTask<AgentContext> ActOnEffectAsync(AgentContext context)
    {
        // 0 — the offering (SPEC.md §4.15, enforced). Selection narrows what a run is SHOWN;
        // with enforcement on, the offering also binds here: an advertised tool the run was not
        // offered is denied before it becomes an act, because a Brain outside this loop's
        // mediation can carry side-channel knowledge of the catalog and name a tool the run was
        // never shown. Caller tools never reach this method (classified before the perimeter),
        // and an undescribed tool keeps its §6.1 treatment.
        if (DeniedBecauseSelectionWithheldIt(context.DirectionType))
        {
            string withheld =
                $"tool '{context.DirectionType}' was not offered to this run: selection "
                    + "withheld it. Choose among the offered tools or answer directly.";

            await this.loggingBroker.LogProcessAsync(
                "Direction",
                $"Selection → DENIED '{context.DirectionType}': not offered to this run");

            await SignalDeniedAsync(context, SelectionDenial);

            return Denied(context, withheld);
        }

        AgentEffect effect = AgentEffect.For(
            runId: AgentRun.Current?.Id ?? string.Empty,
            toolName: context.DirectionType,
            arguments: context.Payload,
            riskLevel: RiskLevelFor(context.DirectionType),
            approvalRequired: RequiresApproval(context.DirectionType),
            scope: ScopeFor(context.DirectionType, context.Payload),

            // Who is acting, asked at the moment the act is described — so the policy broker
            // deciding whether it may happen is told, not merely the record written afterwards
            // (SPEC.md §4.9). Null when the host configured no identity, which claims nothing
            // rather than inventing someone.
            principal: this.identityResolver?.Invoke());

        effect = AfterWhatChangedIt(context, effect);

        // 1 — authorize
        AuthorizationDecision decision = await this.perimeterService.AuthorizeAsync(effect);

        if (decision.Permitted is false)
        {
            await this.loggingBroker.LogProcessAsync(
                "Direction",
                $"Policy → DENIED '{effect.ToolName}': {decision.Reason}");

            await SignalDeniedAsync(context, PolicyDenial);

            return Denied(context, decision.Reason);
        }

        // 1b — the mode's answer for an act nothing named, under Deny. It is decided here with
        // authorization and not at the approval stage, because Deny asks nobody: the act is
        // refused before its intent is recorded, exactly as a policy denial is — told,
        // non-terminal, recoverable. An act RequireApproval names was mentioned, so it travels
        // to its authority below; the mode speaks only for what no permission mentioned.
        if (DeniedBecauseNothingPermitsIt(effect))
        {
            string denial =
                $"tool '{effect.ToolName}' is not permitted: nothing explicitly permits it "
                    + "and the permission mode is Deny";

            await this.loggingBroker.LogProcessAsync(
                "Direction",
                $"Permissions → DENIED '{effect.ToolName}': nothing explicitly permits it");

            await SignalDeniedAsync(context, PolicyDenial);

            return Denied(context, denial);
        }

        // 2 — record the intent, and learn what the ledger knows about this act
        EffectClaim claim = await this.perimeterService.ClaimAsync(effect);

        switch (claim.Verdict)
        {
            case EffectClaimVerdict.Replay:
                return await ReplayedObservedAsync(context, effect, claim.Outcome ?? string.Empty);

            case EffectClaimVerdict.InProgress:
                await SignalDeniedAsync(context, PerimeterDenial);

                return Denied(
                    context,
                    $"'{effect.ToolName}' is already in progress in another run; it was not "
                        + "performed again. Wait for that run, or answer with what you know.");

            case EffectClaimVerdict.Unreconciled:
                await SignalDeniedAsync(context, PerimeterDenial);

                return Unreconciled(context, effect, claim.Record!);
        }

        // 3 — approve, if required
        //
        // Required by name, or by the mode: Ask is the disposition toward everything nobody
        // mentioned, which is the only workable posture for an agent whose targets cannot be
        // enumerated at composition.
        if (effect.ApprovalRequired || AskBecauseNothingPermittedIt(effect))
        {
            // An authority asked the identical question twice stops reading it. A grant is
            // remembered for the tool AND the scope it was given for, exactly — approving a write
            // to one file is not approving writes to every file, and a broader grant is a
            // judgement only the authority can make.
            //
            // Exactly, which is why an act with no named scope remembers nothing: a tool that
            // does not say what it touches (ScopeOf unimplemented — every MCP tool among them)
            // leaves nothing for a later act to match, and remembering the empty scope collapsed
            // the key to the tool name — approving a $10 transfer silently approved the $10,000
            // one. Each such act is its own question; an identical repeat is already replayed by
            // run-once above, before approval is ever reached.
            bool scopeIsNamed = string.IsNullOrEmpty(effect.Scope) is false;

            if (scopeIsNamed
                && AgentRun.Current?.WasGranted(effect.ToolName, effect.Scope) is true)
            {
                await this.loggingBroker.LogProcessAsync(
                    "Direction",
                    $"Approval → already granted '{effect.ToolName}' at '{effect.Scope}'");
            }
            else
            {
                ApprovalDecision approval =
                    await this.perimeterService.RequestApprovalAsync(effect);

                if (approval is not ApprovalDecision.Approved)
                {
                    return await HandleUnapprovedAsync(context, effect, approval);
                }

                if (scopeIsNamed)
                {
                    AgentRun.Current?.RememberGrant(effect.ToolName, effect.Scope);
                }

                await this.loggingBroker.LogProcessAsync(
                    "Direction", $"Approval → APPROVED '{effect.ToolName}'");
            }
        }

        // 4 — execute. A tool that throws leaves the world in an unknown state, and the ledger
        // says so: the claim is marked failed, never released, so a repeat is held rather than
        // performed blind (F-08).
        string output;

        // Said here and nowhere earlier: every refusal and every replay has returned above, so
        // an act that starts is an act that runs (SPEC.md §4.14.2).
        await SignalStartedAsync(context);

        try
        {
            output = await RunToolAsync(context);
        }
        catch (Exception exception)
        {
            await this.perimeterService.RecordFailureAsync(effect, exception.Message);

            throw;
        }

        // Remember that this run performed it, so it can be unwound - before the outcome is
        // recorded, because the store can fail after the act succeeded, and an act that happened
        // must still be compensable. Only here: an effect denied, held for approval, or replayed
        // from the ledger returned above and was never performed by this run, and compensating it
        // would undo something this run did not do (SPEC.md §4.9).
        AgentRun.Current?.RecordPerformed(
            new PerformedEffect(effect.ToolName, effect.Arguments, output)
            {
                IdempotencyKey = effect.IdempotencyKey,
                Scope = effect.Scope,
                RiskLevel = effect.RiskLevel
            });

        // 5 — record the outcome, before the loop advances
        await this.perimeterService.RecordOutcomeAsync(effect, output);

        await this.loggingBroker.LogPayloadAsync(
            "Direction", $"Tool '{effect.ToolName}' input", context.Payload, detail: true);

        await this.loggingBroker.LogPayloadAsync(
            "Direction", $"Tool '{effect.ToolName}' output", output, detail: false);

        await SignalCompletedAsync(context);

        return Observed(context, output);
    }

    private async ValueTask<AgentContext> HandleUnapprovedAsync(
        AgentContext context,
        AgentEffect effect,
        ApprovalDecision approval)
    {
        // The act was held, not performed, so the claim taken when its intent was recorded is
        // given back (SPEC.md §4.9). Leaving it standing would make the approval unusable when it
        // finally arrives: the authority says yes, the resumed run proposes the act, and the
        // ledger reports it as already done.
        await this.perimeterService.ReleaseClaimAsync(effect);

        if (approval is ApprovalDecision.Denied)
        {
            string denial = $"approval denied for '{effect.ToolName}'";

            await this.loggingBroker.LogProcessAsync(
                "Direction", $"Approval → DENIED '{effect.ToolName}'; the claim was released");

            await SignalDeniedAsync(context, PerimeterDenial);

            return Denied(context, denial);
        }

        // Pending. The act is held, not performed — waiting is not consent (SPEC.md §4.9).
        await this.loggingBroker.LogProcessAsync(
            "Direction",
            $"Approval → PENDING '{effect.ToolName}'; the effect was not performed "
                + "and the claim was released");

        return context with
        {
            Result = $"'{effect.ToolName}' is waiting for approval before it can run.",

            // The act travels with the pause, so whoever resumes can be shown what they are
            // permitting rather than only that something is waiting (SPEC.md §4.11).
            PendingEffect = effect,
            Status = AgentStatus.AwaitingApproval
        };
    }

    // Compensation (SPEC.md §4.9, Invariant 7). Run-once makes an effect safe to PROPOSE twice;
    // compensation is for the effects that cannot be made idempotent at all — a payment sent, a
    // message delivered — where the only way back is a second, opposite act.
    //
    // It unwinds in reverse order, because a later effect may depend on an earlier one: undoing
    // the booking before the payment it paid for would leave the payment attached to nothing.
    public async ValueTask<IReadOnlyList<CompensationOutcome>> CompensateRunAsync()
    {
        AgentRun? run = AgentRun.Current;

        if (run is null)
        {
            return [];
        }

        List<CompensationOutcome> outcomes = [];

        foreach (PerformedEffect effect in run.PerformedEffects.Reverse())
        {
            CompensationOutcome outcome = await CompensateEffectAsync(effect);

            await this.loggingBroker.LogPayloadAsync(
                "Direction",
                $"Compensate '{effect.ToolName}' {(outcome.Undone ? "UNDONE" : "STANDS")}",
                outcome.Detail,
                detail: false);

            outcomes.Add(outcome);
        }

        return outcomes;
    }

    // Best effort per effect. A reversal is itself an act against the world, and acts fail;
    // abandoning the rest because this one refused would leave more standing, not less.
    private async ValueTask<CompensationOutcome> CompensateEffectAsync(PerformedEffect effect)
    {
        string stands = $"'{effect.ToolName}' could not be undone; the effect stands.";

        try
        {
            // The intent goes on the record before the reversal is attempted (F-08): a process
            // that dies between the two leaves a ledger that says compensation was owed, which
            // is reconcilable, rather than one that says the act simply stands.
            await this.perimeterService.RecordCompensationIntentAsync(effect.IdempotencyKey);

            string reversal = await this.executionService.CompensateAsync(
                effect.ToolName, effect.Arguments, effect.Outcome);

            if (string.IsNullOrEmpty(reversal))
            {
                return new CompensationOutcome(effect.ToolName, Undone: false, Detail: stands);
            }

            await this.perimeterService.RecordCompensationAsync(effect.IdempotencyKey, reversal);

            return new CompensationOutcome(effect.ToolName, Undone: true, Detail: reversal);
        }
        catch (Exception)
        {
            return new CompensationOutcome(effect.ToolName, Undone: false, Detail: stands);
        }
    }

    private ValueTask<string> RunToolAsync(AgentContext context) =>
        this.executionService.RunAsync(context.DirectionType, context.Payload);

    // An earlier attempt whose fate is unknown ends the turn waiting on the caller (SPEC.md
    // §4.9, §4.11): the act travels as the pending effect, key included, so whoever holds the
    // ledger can check the world, record the real outcome or release the claim, and resume.
    // Performing it blind could do it twice; presuming it done could leave it never done.
    private static AgentContext Unreconciled(
        AgentContext context,
        AgentEffect effect,
        EffectRecord record) =>
        context with
        {
            Result =
                $"'{effect.ToolName}' has an earlier attempt in the ledger with no usable outcome "
                    + $"(state: {record.State}, claimed {record.ClaimedOn:u}); reconcile the "
                    + "ledger against the world - record the real outcome, or release the claim - "
                    + "before this act can run again.",
            PendingEffect = effect,
            Status = AgentStatus.AwaitingInput
        };

    // A denial is non-terminal: the agent is told and may choose a permitted path on the next
    // turn, exactly as it recovers from a malformed call (SPEC.md §4.6, §4.9).
    private static AgentContext Denied(AgentContext context, string reason) =>
        context with
        {
            Result = reason,
            Observations = [.. context.Observations, $"{context.DirectionType}: {reason}"],
            ToolExchanges = WithExchange(context, reason),
            Status = AgentStatus.Working
        };

    // A call the model made gets an answer, whatever the answer is. A denial and a withheld
    // result are answers; leaving the call unanswered would strand it, and some providers reject
    // a conversation whose tool call has no matching tool message (SPEC.md §6).
    //
    // Whether the ledger answered it rather than the tool rides with it (SPEC.md §3.2, v1.14): a
    // loop that counts a run's asks has to tell a replay from a call that ran.
    private static IReadOnlyList<ToolExchange> WithExchange(
        AgentContext context,
        string result,
        bool replayed = false) =>
        string.IsNullOrEmpty(context.ToolCallId)
            ? context.ToolExchanges
            : [.. context.ToolExchanges,
                new ToolExchange(
                    context.ToolCallId, context.DirectionType, context.Payload, result)
                {
                    Replayed = replayed
                }];

    private static AgentContext Observed(AgentContext context, string output, bool replayed = false) =>
        context with
        {
            Result = output,
            Observations = [.. context.Observations, $"{context.DirectionType}: {output}"],

            // On the native path the result is also kept beside the call that asked for it, so
            // the next turn can hand it back as a tool message rather than as narration
            // (SPEC.md §6). Observations still carry it too: they are what the V0 path reads,
            // and what the trace and the Judge read on both.
            ToolExchanges = WithExchange(context, output, replayed),

            Status = AgentStatus.Working
        };

    // The host classifies first, because it is accountable for the deployment and can speak for
    // tools it did not write. Then the tool, which is the only thing that knows what it does.
    // Requiring approval still implies Irreversible when nobody said otherwise — that is what it
    // meant before, and a list written against an earlier release keeps its meaning.
    //
    // What is gone is the coupling that made RiskLevel.Sensitive unreachable: risk and approval
    // were one predicate over one collection, so a tool was Irreversible if it needed approval and
    // Safe if it did not, and the middle level named a state the framework could not produce.
    private RiskLevel RiskLevelFor(string toolName)
    {
        if (this.declaredRisk.TryGetValue(toolName, out RiskLevel hostDeclared))
        {
            return hostDeclared;
        }

        if (this.toolRisk.TryGetValue(toolName, out RiskLevel toolDeclared)
            && toolDeclared is not RiskLevel.Safe)
        {
            return toolDeclared;
        }

        return this.irreversibleToolNames.Contains(toolName)
            ? RiskLevel.Irreversible
            : RiskLevel.Safe;
    }

    // What the act is about to touch, as the tool named it. The framework never parses arguments:
    // only the tool knows what its own arguments mean, and a host reinventing that parsing inside
    // a policy delegate is how every deployment ends up with a different, unchecked answer.
    // Once is a replay, with a note saying so. From the third identical ask on it is the note
    // alone: the bytes have been handed back twice, and a third copy costs the person context and
    // buys the model nothing it did not already have (SPEC.md §4.9, v1.14). This implementation
    // never trims a conversation, so the answer the note points to is always still in view.
    private async ValueTask<AgentContext> ReplayedObservedAsync(
        AgentContext context,
        AgentEffect effect,
        string outcome)
    {
        int replays = AgentRun.Current?.RecordReplay(effect.IdempotencyKey) ?? 1;

        if (replays < 2)
        {
            return Observed(context, Replayed(effect.ToolName, outcome), replayed: true);
        }

        await this.loggingBroker.LogProcessAsync(
            "Direction",
            $"'{effect.ToolName}' asked for a third time with the same arguments → note only");

        return Observed(context, ReplayedAgain(effect.ToolName), replayed: true);
    }

    private static string ReplayedAgain(string toolName) =>
        $"[{toolName} was asked for a third time with the same arguments. Its answer is above, from "
            + "the first time, and is not repeated. Use it, ask for something different, or answer.]";

    // The same outcome, and the one thing the Brain did not already have (SPEC.md §4.9, v1.14).
    //
    // Run-once is right that the act runs once. What it hands back is the first outcome, and a
    // model reading its own earlier answer back reads exactly what it was looking at when it decided
    // to ask, so it decides the same thing again. The outcome comes first and whole, because that is
    // the point of a replay and something downstream may be looking for a value inside it; the note
    // is added after, saying only what is true.
    private static string Replayed(string toolName, string outcome) =>
        $"{outcome}\n\n[{toolName} already ran in this run with the same arguments, and this is what "
            + "it said then. Asking again returns this same answer. Use it and do something else.]";

    // A look after a write to the same place is a new question, not the old one asked again
    // (SPEC.md §4.9, v1.14).
    //
    // The ledger remembers what a read said and replays it to the same read for the rest of the
    // run, which is right for an act and wrong for a look at something an act has since changed.
    // Watched in both reference implementations: a model edited a file, read it back to check, and
    // was handed the file as it was before the edit.
    //
    // So a Safe act whose scope this run has since written to is claimed under a key that counts
    // the writes. It runs, and a second identical look after the same writes replays as before.
    // Counted from what the run performed rather than from native exchanges, so it holds on the
    // text protocol too. An act that is not Safe keeps its key exactly: a transfer proposed twice is
    // one transfer, whatever else happened in between.
    //
    // The exchanges still count, for a run resumed with a conversation: resumed, a run keeps its
    // identity, so the ledger still holds the look from before the pause, and it begins with
    // nothing performed. The writes before the pause are in the exchanges it was handed. Whichever
    // saw more writes saw what happened.
    private AgentEffect AfterWhatChangedIt(AgentContext context, AgentEffect effect)
    {
        if (effect.RiskLevel is not RiskLevel.Safe || string.IsNullOrEmpty(effect.Scope))
        {
            return effect;
        }

        int performedWrites = AgentRun.Current?.WritesTo(effect.Scope) ?? 0;
        int exchangedWrites = ExchangedWritesTo(context, effect.Scope);
        int writes = Math.Max(performedWrites, exchangedWrites);

        return writes is 0 ? effect : effect.AfterWrites(writes);
    }

    private int ExchangedWritesTo(AgentContext context, string scope)
    {
        return context.ToolExchanges.Count(exchange =>
            RiskLevelFor(exchange.ToolName) is not RiskLevel.Safe
                && string.Equals(ScopeFor(exchange.ToolName, exchange.ArgumentsJson), scope, StringComparison.Ordinal));
    }

    private string ScopeFor(string toolName, string arguments) =>
        this.toolScope.TryGetValue(toolName, out Func<string, string>? scopeOf)
            ? scopeOf(arguments)
            : string.Empty;

    // The mode speaks only for what the explicit permissions did not mention. An allow-list that
    // names the tool has already answered the question — asking anyway would make the list
    // meaningless — and a host policy broker is assumed to have said what it meant, because the
    // framework cannot tell a considered yes from an incidental one.
    private bool AskBecauseNothingPermittedIt(AgentEffect effect) =>
        this.permissionMode is PermissionMode.Ask
            && this.explicitlyPermits?.Invoke(effect) is not true;

    // Deny's twin of the predicate above, sharing its reading of "explicitly permitted" so the
    // two modes cannot drift: an allow-list entry names the act, and a RequireApproval name
    // routes it to an authority instead. Everything else is refused.
    private bool DeniedBecauseNothingPermitsIt(AgentEffect effect) =>
        this.permissionMode is PermissionMode.Deny
            && effect.ApprovalRequired is false
            && this.explicitlyPermits?.Invoke(effect) is not true;

    private bool RequiresApproval(string toolName) =>
        this.irreversibleToolNames.Contains(toolName);

    // Enforcement speaks only where selection spoke: a run with no recorded offering (no
    // selector configured) has nothing to enforce, and a name selection never saw (undescribed,
    // §6.1) is not selection's to withhold.
    private bool DeniedBecauseSelectionWithheldIt(string toolName) =>
        this.enforceSelection
            && AgentRun.Current?.OfferedTools is { } offered
            && IsAdvertised(toolName)
            && offered.Contains(toolName, StringComparer.OrdinalIgnoreCase) is false;

    // Advertised is what selection could have offered: the agent's described tools, and the
    // described remote tools this run discovered. Enforcement used to check the local set alone,
    // so an unoffered remote call went through (principal review 2026-09-04, F-04).
    private bool IsAdvertised(string toolName) =>
        this.advertisedToolNames.Contains(toolName)
            || (AgentRun.Current?.RemoteTools ?? []).Any(tool =>
                string.IsNullOrWhiteSpace(tool.Description) is false
                    && tool.Name.Equals(toolName, StringComparison.OrdinalIgnoreCase));
}
