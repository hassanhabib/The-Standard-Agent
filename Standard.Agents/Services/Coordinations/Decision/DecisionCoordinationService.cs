// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Globalization;
using System.Runtime.CompilerServices;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Foundations.Contracts;
using Standard.Agents.Models.Foundations.Gates;
using Standard.Agents.Models.Foundations.Judges;
using Standard.Agents.Models.Loggings;
using Standard.Agents.Models.Orchestrations.Agents;
using Standard.Agents.Services.Orchestrations.Decision.Guardians;
using Standard.Agents.Services.Orchestrations.Decision.Inferences;

namespace Standard.Agents.Services.Coordinations.Decision;

// The Decision nature: two regions, and the judgment between them.
//
// Inference asks the model and reads its answer; Guardian screens what goes in and scores what
// comes out. The loop that runs them — screen, resolve a skill conflict, decide, judge, revise —
// belongs to neither, because every step of it depends on the other region's result.
public partial class DecisionCoordinationService : IDecisionCoordinationService
{
    // A guardian that emits one of these is trying to ANSWER rather than classify. Invariant 6
    // holds structurally either way - a verdict is only ever read as a classification - but the
    // attempt is recorded, because it is exactly the event a security review needs to see.
    private const string ActionPrefix = "ACTION:";
    private const string ToolPrefix = "TOOL:";
    private const string FinalPrefix = "FINAL:";
    private const string TransferPrefix = "TRANSFER:";
    private const string SayPrefix = "SAY:";

    // The revision is the answer the user reads, so the model is told to write it for the user:
    // left to itself, a model answering a review explains itself to the reviewer, and that
    // explanation would reach the user as the opening of the answer.
    private const string RevisionInstruction =
        "Reply with the revised answer alone, written for the user, with no remarks about the "
            + "review, the draft or these observations.";

    // What the next attempt is told after a non-decision (SPEC.md §6.2). The draft itself is
    // not repeated: an empty one has nothing to repeat.
    private const string EmptyReplyFeedback =
        "A previous reply was empty: no words and no tool call. An empty reply is never an "
            + "answer. Reply with one tool call, or with the answer written for the user.";

    // Words the provider cut at its output limit were the model's working, never a reply: told so,
    // and told to take a smaller step, because the same step asked again ends the same way.
    private const string CutOffReplyFeedback =
        "A previous reply was cut off at the output limit after {0} tokens, before it made a tool "
            + "call or finished an answer, so it was discarded and nobody read it. Take a smaller "
            + "step this time: one tool call, or a shorter answer written for the user. Never "
            + "repeat a reply that long.";

    // The wire's word for a generation stopped at max_tokens (SPEC.md §6.2).
    private const string LengthFinishReason = "length";

    private const string RefuseVerdict = "refuse";
    private const string RouteVerdict = "route";
    private const string RefuseDirection = "Refuse";
    private const string ReturnResponseDirection = "ReturnResponse";
    private const string RespondIntent = "Respond";
    private const string AwaitInputDirection = "AwaitInput";
    private const string ConflictPrefix = "CONFLICT:";
    private const string ConflictOptionSeparator = "||";
    private const string ConflictLabelSeparator = "|";
    private const string PreferencePrefix = "SKILL_PREFERENCE::";
    private const string RefusalMessage = "I'm not able to help with that.";

    private const double MinimumAcceptableScore = 0.3;

    private readonly IInferenceOrchestrationService inferenceService;
    private readonly IGuardianOrchestrationService guardianService;
    private readonly ILoggingBroker loggingBroker;

    // The shape every answer is held to, or empty. Configuration rather than a collaborator — it
    // is a string the host chose, and the foundation treats an empty one as no check at all.
    private readonly string contractSchema;

    public DecisionCoordinationService(
        IInferenceOrchestrationService inferenceService,
        IGuardianOrchestrationService guardianService,
        ILoggingBroker loggingBroker,
        string? contractSchema = null)
    {
        this.inferenceService = inferenceService;
        this.guardianService = guardianService;
        this.loggingBroker = loggingBroker;
        this.contractSchema = contractSchema ?? string.Empty;
    }

    // The loop screens what a tool returned before it can become an observation. It asks here
    // because the Gate is Decision's foundation, and an instruction arriving inside data is the
    // same category of thing as an instruction arriving in a prompt.
    public ValueTask<string> ScreenAsync(string text) =>
        this.guardianService.ScreenAsync(text);

    public ValueTask<AgentContext> ThinkAsync(AgentContext context) =>
    TryCatch(async () =>
    {
        ValidateContext(context);

        context = FreshOfLastTurn(context);

        string verdict = await this.guardianService.ScreenAsync(context.Prompt);

        AgentContext? refused = await RefusedByGateAsync(context, verdict);

        if (refused is not null)
        {
            return refused;
        }

        context = await RoutedByGateAsync(context, verdict);

        (AgentContext resolvedContext, bool isTerminal) =
            await ResolveSkillConflictAsync(context);

        if (isTerminal)
        {
            return resolvedContext;
        }

        context = resolvedContext;

        AgentContext decided = await this.inferenceService.DecideAsync(context);

        bool isFinalAnswer =
            decided.DirectionType.Equals(
                ReturnResponseDirection,
                StringComparison.OrdinalIgnoreCase);

        if (isFinalAnswer is false)
        {
            return decided;
        }

        // A final draft that is not a decision is sent back, not judged and not returned
        // (SPEC.md §6.2): the one rule for every shape of it, batched or streamed.
        AgentContext? notDecided = await RevisingANonDecisionAsync(context, decided);

        if (notDecided is not null)
        {
            return notDecided;
        }

        (AgentContext? revising, _) = await RuledByGuardiansAsync(context, decided);

        if (revising is not null)
        {
            return revising;
        }

        // Every guardian has passed, so this draft is an answer. It cannot be carrying a stale
        // Revising: both doors clear the last turn's verdict on entry, so Revising only ever
        // leaves this service when a guardian set it THIS turn.
        return decided;
    });

    // One verdict sequence for every final draft, whichever door it arrived through (SPEC.md
    // §7.6): the Judge on the merits, then the Contract on the shape — in that order,
    // deliberately, because a draft that is wrong on the merits should be told that, not told
    // its punctuation is off; two rejections in one turn would spend a turn teaching the model
    // the lesser of them. This method is the ONLY copy: the streamed contract hole existed
    // precisely because the sequence was written out once per door, so one door got the third
    // guardian and the other did not. Logging lives here too, so the two doors cannot drift in
    // what the trace shows.
    //
    // Returns the Revising context carrying the rejection feedback, or null when the draft
    // stands, and the guardians' rulings in the order they ruled, for the stream to voice
    // (SPEC.md §4.14.2). The batched door reads only the first; one copy serves both.
    private async ValueTask<(AgentContext? Revising, IReadOnlyList<AgentStreamEvent> Rulings)>
        RuledByGuardiansAsync(
        AgentContext context,
        AgentContext decided)
    {
        Judgement judgement =
            await this.guardianService.EvaluateAsync(task: context.Prompt, candidate: decided.Payload);

        string judgeOutcome = judgement.Score < MinimumAcceptableScore
            ? $"REJECT: {judgement.Reason}".TrimEnd(':', ' ')
            : "ACCEPT";

        await this.loggingBroker.LogProcessAsync(
            "Decision", $"Judge → scored {judgement.Score:F2} → {judgeOutcome}");

        if (judgement.Score < MinimumAcceptableScore)
        {
            AgentContext revising =
                Revising(context, decided, RevisionFeedback(judgement, decided.Payload));

            return (revising,
                [Signalled("judge rejected the draft; revising", AgentSignalKind.JudgeRejected)]);
        }

        AgentStreamEvent judgeAccepted =
            Signalled("judge accepted the draft", AgentSignalKind.JudgeAccepted);

        // The shape check runs after the Judge and not before it, deliberately: a draft that is
        // wrong on the merits should be told that, not told its punctuation is off. Two rejections
        // in one turn would spend a turn teaching the model the lesser of them.
        //
        // The schema is the one that SURVIVED precedence, riding the context from the boundary
        // (docs/per-request-inference.md §4.1). The configured field remains only for a context
        // built by hand, where it says exactly what the boundary would have seeded.
        ContractVerdict shape =
            await this.guardianService.CheckShapeAsync(
                decided.Payload,
                context.Inference?.ResponseSchemaJson ?? this.contractSchema);

        if (shape.Satisfied is false)
        {
            // A rejection the trace does not explain is a turn nobody can account for.
            await this.loggingBroker.LogProcessAsync(
                "Decision",
                $"Contract → REJECTED: {shape.Reason}");

            AgentContext revising =
                Revising(context, decided, ShapeFeedback(shape, decided.Payload));

            return (revising,
                [judgeAccepted,
                    Signalled(
                        "contract rejected the draft; revising",
                        AgentSignalKind.ContractRejected)]);
        }

        return (null, [judgeAccepted]);
    }

    // A draft sent back for another attempt, whoever sent it: the feedback joins the
    // observations so the next Brain attempt revises against it rather than blind (SPEC.md
    // §4.3), and the draft's cost rides out, because the loop bills the turn from the context
    // this hands back — a revision loop the budget cannot see is exactly where a run burns
    // tokens fastest (§4.10).
    private static AgentContext Revising(AgentContext context, AgentContext decided, string feedback) =>
        context with
        {
            Observations = [.. context.Observations, feedback],
            Status = AgentStatus.Revising,
            PromptTokens = decided.PromptTokens,
            CompletionTokens = decided.CompletionTokens,
            UsageIsEstimated = decided.UsageIsEstimated,

            // What the draft said while it was drafted is the draft's, not the turn before it.
            Narration = decided.Narration
        };

    // A decision is one of two things: a tool call, or an answer the user can read. A final draft
    // that is neither is a non-decision (SPEC.md §6.2): no words and no call, or words the
    // provider cut at its output limit before they ended. It is not an answer, and not a draft the
    // Judge can score, so it is sent back as a revision with the fact said, exactly as a malformed
    // call is a turn the agent recovers from (§6.1). Returned as-is, it used to become the run's
    // answer: an empty payload a host then refused downstream, so the turn ended as a fault; or
    // the model's own working, cut mid-sentence, read by the person as a draft. Null when the
    // draft is a decision.
    private async ValueTask<AgentContext?> RevisingANonDecisionAsync(
        AgentContext context,
        AgentContext decided)
    {
        string? feedback = NonDecisionFeedback(decided);

        if (feedback is null)
        {
            return null;
        }

        await this.loggingBroker.LogProcessAsync(
            "Decision", $"Non-decision → {NonDecisionName(decided)}; revising");

        return Revising(context, decided, feedback);
    }

    private static string? NonDecisionFeedback(AgentContext decided)
    {
        if (string.IsNullOrWhiteSpace(decided.Payload))
        {
            return EmptyReplyFeedback;
        }

        if (WasCutOff(decided))
        {
            return string.Format(
                CultureInfo.InvariantCulture, CutOffReplyFeedback, decided.CompletionTokens);
        }

        return null;
    }

    private static string NonDecisionName(AgentContext decided) =>
        string.IsNullOrWhiteSpace(decided.Payload)
            ? "empty reply"
            : $"reply cut off at the output limit after {decided.CompletionTokens} tokens";

    // The provider's own word that it stopped the model, not the model's choice to stop. A tool
    // call that arrived whole is a decision whatever the reason says; only a final draft is
    // read against it, and the text path reports no reason, so it is never cut off here.
    private static bool WasCutOff(AgentContext decided) =>
        decided.FinishReason.Equals(LengthFinishReason, StringComparison.OrdinalIgnoreCase);

    // Aimed, not scolding. A revision the model cannot act on is a turn spent for nothing, so the
    // validator's complaint is repeated verbatim rather than summarised into "invalid".
    private static string ShapeFeedback(ContractVerdict verdict, string draft) =>
        $"A previous draft was rejected because {verdict.Reason}. Reply with JSON matching the "
            + $"required shape and nothing else. The draft was: {draft}";

    private static string RevisionFeedback(Judgement judgement, string draft) =>
        string.IsNullOrWhiteSpace(judgement.Reason)
            ? $"A previous draft was rejected on review. {RevisionInstruction} The draft was: {draft}"
            : $"A previous draft was rejected on review — {judgement.Reason}. "
                + $"{RevisionInstruction} The draft was: {draft}";

    // The streamed door, mapped like the batched one: a fault surfaces in the same family
    // ThinkAsync's TryCatch produces, whichever door the prompt entered by.
    public IDecisionStream ThinkStreamAsync(
        AgentContext context,
        CancellationToken cancellationToken = default) =>
        new DecisionStream(setResult =>
            MappedStreamAsync(
                StreamThinkAsync(context, setResult, cancellationToken),
                cancellationToken));

    private async IAsyncEnumerable<AgentStreamEvent> MappedStreamAsync(
        IAsyncEnumerable<AgentStreamEvent> stream,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using IAsyncEnumerator<AgentStreamEvent> segments =
            stream.GetAsyncEnumerator(cancellationToken);

        while (true)
        {
            AgentStreamEvent segment;

            try
            {
                if (await segments.MoveNextAsync() is false)
                {
                    break;
                }

                segment = segments.Current;
            }
            catch (Exception exception)
            {
                throw await MappedAndLoggedAsync(exception);
            }

            yield return segment;
        }
    }

    private async IAsyncEnumerable<AgentStreamEvent> StreamThinkAsync(
        AgentContext context,
        Action<AgentContext> setResult,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        context = FreshOfLastTurn(context);

        // Asked before screening, because screening is what fills the run's verdicts: a prompt
        // the run already ruled on is not screened again, and is not accepted again either.
        bool screenedBefore = WasScreenedBefore(context.Prompt);

        string verdict = await this.guardianService.ScreenAsync(context.Prompt);

        AgentContext? refused = await RefusedByGateAsync(context, verdict);

        if (refused is not null)
        {
            setResult(refused);

            yield return Signalled("gate refused the request", AgentSignalKind.GateRefused);

            yield break;
        }

        context = await RoutedByGateAsync(context, verdict);

        // A request the gate let in was never voiced, so a consumer could show a refusal and
        // never an acceptance (SPEC.md §4.14.2). A route is an acceptance with a label.
        if (screenedBefore is false)
        {
            yield return Signalled("gate accepted the request", AgentSignalKind.GateAccepted);
        }

        (AgentContext resolvedContext, bool isTerminal) =
            await ResolveSkillConflictAsync(context);

        if (isTerminal)
        {
            setResult(resolvedContext);

            yield return new AgentStreamEvent(
                AgentStreamEventType.Status,
                resolvedContext.DirectionType == AwaitInputDirection
                    ? "skills conflict; asking for clarification"
                    : "learned your skill preference");

            yield break;
        }

        context = resolvedContext;

        AgentContext decided = context;

        IAsyncEnumerable<AgentStreamEvent> drafting =
            this.inferenceService.DecideStreamAsync(
                context,
                setDecided: interpreted => decided = interpreted,
                cancellationToken: cancellationToken);

        await foreach (AgentStreamEvent segment in drafting.WithCancellation(cancellationToken))
        {
            yield return segment;
        }

        bool isFinalAnswer = decided.DirectionType.Equals(
            ReturnResponseDirection, StringComparison.OrdinalIgnoreCase);

        if (isFinalAnswer is false)
        {
            setResult(decided);

            yield return new AgentStreamEvent(
                AgentStreamEventType.Status, $"using tool: {decided.DirectionType}");

            yield break;
        }

        // The batched door's rule, on this door too: a non-decision is sent back, not judged and
        // not returned, and the consumer learns it as data (SPEC.md §4.14.2, §6.2).
        AgentContext? notDecided = await RevisingANonDecisionAsync(context, decided);

        if (notDecided is not null)
        {
            setResult(notDecided);

            yield return Signalled("the draft was not a decision; revising", AgentSignalKind.NonDecision);

            yield break;
        }

        // The identical verdict sequence the batched door runs — one copy, so neither door can
        // hold a guardian the other lacks.
        (AgentContext? revising, IReadOnlyList<AgentStreamEvent> rulings) =
            await RuledByGuardiansAsync(context, decided);

        if (revising is not null)
        {
            setResult(revising);
        }

        foreach (AgentStreamEvent ruling in rulings)
        {
            yield return ruling;
        }

        if (revising is not null)
        {
            yield break;
        }

        // The shape check, exactly as the batched path runs it — the streamed loop used to skip
        // it, which made streaming the way to receive an answer the Contract would have refused.
        // A control a caller can step around by changing method is not a control (SPEC.md §7.6).
        ContractVerdict shape =
            await this.guardianService.CheckShapeAsync(
                decided.Payload,
                context.Inference?.ResponseSchemaJson ?? this.contractSchema);

        if (shape.Satisfied is false)
        {
            await this.loggingBroker.LogProcessAsync(
                "Decision",
                $"Contract → REJECTED: {shape.Reason}");

            setResult(context with
            {
                Observations =
                [
                    .. context.Observations,
                    ShapeFeedback(shape, decided.Payload)
                ],

                Status = AgentStatus.Revising
            });

            yield return Signalled(
                "contract rejected the draft; revising",
                AgentSignalKind.ContractRejected);

            yield break;
        }

        setResult(decided.Status is AgentStatus.Revising
            ? decided with { Status = AgentStatus.Working }
            : decided);
    }

    // A request screened once is accepted or refused once (SPEC.md §4.14.2): a later turn of
    // the same run reads the verdict the run already holds, and that is not a new decision.
    private static bool WasScreenedBefore(string prompt) =>
        AgentRun.Current?.TryGetVerdict(prompt, out _) is true;

    // A status that voices a guardian's ruling, carrying the ruling as data beside the prose
    // (SPEC.md §4.14.2). The guardians' rulings name their own subject, so it carries none.
    private static AgentStreamEvent Signalled(string description, AgentSignalKind kind) =>
        new(AgentStreamEventType.Status, description)
        {
            Signal = new AgentSignal(kind, [])
        };

    // The Gate's refusal, handled once for both doors: the verdict never becomes the answer —
    // it is recorded as RawReply and the reply is the fixed refusal message. Null when the Gate
    // did not refuse. Logged here so both doors narrate the same line.
    private async ValueTask<AgentContext?> RefusedByGateAsync(AgentContext context, string verdict)
    {
        if (IsRefusal(verdict) is false)
        {
            return null;
        }

        await this.loggingBroker.LogPayloadAsync(
            "Decision", "Gate REFUSE", verdict.ReplaceLineEndings(" ").Trim(), detail: false);

        return context with
        {
            Intent = RefuseDirection,
            DirectionType = RefuseDirection,
            Payload = RefusalMessage,
            RawReply = verdict
        };
    }

    // Everything else the Gate's verdict carries, handled once for both doors. Invariant 6
    // holds structurally either way — a verdict is only ever read as a classification, so a
    // Gate that emits FINAL: or ACTION: falls through to the Brain and its text never becomes
    // the answer — but the overreach is recorded (§7.6), because a guardian trying to answer is
    // exactly the event a security review needs to see. A route label rides through as Data;
    // this used to happen on the streamed door only, so a routing Gate steered skill selection
    // for streaming callers and was silently ignored for batched ones.
    private async ValueTask<AgentContext> RoutedByGateAsync(AgentContext context, string verdict)
    {
        if (IsGuardianOverreach(verdict))
        {
            await LogGuardianOverreachAsync();
        }

        await this.loggingBroker.LogPayloadAsync(
            "Decision",
            IsRoute(verdict) ? "Gate ROUTE" : "Gate ACCEPT",
            verdict.ReplaceLineEndings(" ").Trim(),
            detail: false);

        return IsRoute(verdict)
            ? context with { Route = ExtractRouteLabel(verdict) }
            : context;
    }

    // Status and cost are Decision's OUTPUTS: what THIS turn's guardians concluded, and what
    // THIS turn's model calls consumed. The incoming context may still carry the previous
    // turn's — Interpret builds every decided context with `context with { ... }`, which copies
    // both forward — and either one leaking back out is a shipped defect: a stale Revising made
    // the loop skip Direction and spin (an accepted draft refused at the cap; a tool call
    // proposed after a rejection swallowed), and a stale token count made MeasuredAsync read
    // "the provider already reported" on every turn after the first, so the text protocol was
    // billed turn 1's figure forever. Cleared once, at both doors, so no branch below can leak
    // either.
    private static AgentContext FreshOfLastTurn(AgentContext context) =>
        context with
        {
            Status = context.Status is AgentStatus.Revising
                ? AgentStatus.Working
                : context.Status,

            PromptTokens = 0,
            CompletionTokens = 0,
            UsageIsEstimated = false,

            // Narration is a turn's output too: a refusal or conflict path below bypasses
            // Interpret, and last turn's prose leaking out would be voiced over this turn.
            Narration = "",

            // So is the finish reason: a text-path turn reports none, and a native turn's
            // "length" must never be read against the next turn's answer.
            FinishReason = ""
        };

    private async ValueTask<(AgentContext Context, bool IsTerminal)> ResolveSkillConflictAsync(
        AgentContext context)
    {
        if (string.IsNullOrWhiteSpace(context.SystemPrompt))
        {
            return (context, false);
        }

        string verdict = await this.guardianService.DetectConflictAsync(context.SystemPrompt);
        SkillConflict? conflict = ParseConflict(verdict);

        if (conflict is null)
        {
            return (context, false);
        }

        string key = ConflictKey(conflict);
        string? preferred = FindPreference(context.Observations, key);

        if (preferred is not null)
        {
            AgentContext resolvedContext = context with
            {
                Observations =
                [
                    .. context.Observations,
                    $"The user resolved a skill conflict in favor of '{preferred}'; "
                        + "follow it and ignore the conflicting instruction."
                ]
            };

            return (resolvedContext, false);
        }

        SkillDirective? chosen = MatchChoice(context.Prompt, conflict);

        if (chosen is not null)
        {
            AgentContext learnedContext = context with
            {
                Intent = RespondIntent,
                DirectionType = ReturnResponseDirection,
                Payload = $"Understood — I'll follow '{chosen.Skill}' for that from now on.",
                Remember = $"{PreferencePrefix}{key}::{chosen.Skill}",
                RawReply = verdict
            };

            return (learnedContext, true);
        }

        AgentContext questionContext = context with
        {
            Intent = AwaitInputDirection,
            DirectionType = AwaitInputDirection,
            Payload = BuildClarificationQuestion(conflict),
            RawReply = verdict
        };

        return (questionContext, true);
    }

    private static string ConflictKey(SkillConflict conflict) =>
        string.Join(
            "|",
            conflict.Options
                .Select(option => option.Skill.Trim().ToLowerInvariant())
                .OrderBy(label => label));

    private static string? FindPreference(IReadOnlyList<string> observations, string key)
    {
        string prefix = $"{PreferencePrefix}{key}::";

        string? record = observations.LastOrDefault(observation =>
            observation.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

        return record?[prefix.Length..];
    }

    private static SkillDirective? MatchChoice(string prompt, SkillConflict conflict) =>
        conflict.Options.FirstOrDefault(option =>
            prompt.Contains(option.Skill, StringComparison.OrdinalIgnoreCase));

    private static SkillConflict? ParseConflict(string verdict)
    {
        string trimmed = (verdict ?? string.Empty).Trim();

        if (trimmed.StartsWith(ConflictPrefix, StringComparison.OrdinalIgnoreCase) is false)
        {
            return null;
        }

        List<SkillDirective> options = trimmed[ConflictPrefix.Length..]
            .Split(
                ConflictOptionSeparator,
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ToDirective)
            .ToList();

        return options.Count >= 2 ? new SkillConflict(options) : null;
    }

    private static SkillDirective ToDirective(string option)
    {
        string[] parts = option.Split(
            ConflictLabelSeparator, count: 2, StringSplitOptions.TrimEntries);

        return parts.Length == 2
            ? new SkillDirective(parts[0], parts[1])
            : new SkillDirective(option, option);
    }

    private static string BuildClarificationQuestion(SkillConflict conflict)
    {
        string choices = string.Join(" or ", conflict.Options.Select(option => option.Skill));

        return $"Your skills give conflicting instructions. Should I follow: {choices}?";
    }

    private static bool IsRefusal(string verdict) =>
verdict.TrimStart().StartsWith(RefuseVerdict, StringComparison.OrdinalIgnoreCase);

    private static bool IsRoute(string verdict) =>
        verdict.TrimStart().StartsWith(RouteVerdict, StringComparison.OrdinalIgnoreCase);

    private ValueTask LogGuardianOverreachAsync() =>
        this.loggingBroker.LogProcessAsync(
            "Decision",
            "Gate overreach — a guardian tried to answer or act instead of classifying; "
                + "neutralized and passed to the Brain "
                + "(Invariant 6: a guardian is never the Brain)");

    // SAY: belongs here too — narration is a voice, and a guardian is never a voice.
    private static bool IsGuardianOverreach(string verdict) =>
        verdict.Contains(FinalPrefix, StringComparison.OrdinalIgnoreCase)
            || verdict.Contains(ActionPrefix, StringComparison.OrdinalIgnoreCase)
            || verdict.Contains(ToolPrefix, StringComparison.OrdinalIgnoreCase)
            || verdict.Contains(TransferPrefix, StringComparison.OrdinalIgnoreCase)
            || verdict.Contains(SayPrefix, StringComparison.OrdinalIgnoreCase);

    private static string ExtractRouteLabel(string verdict)
    {
        string label = verdict.TrimStart()[RouteVerdict.Length..];

        return label.TrimStart(':', ' ').ReplaceLineEndings(" ").Trim();
    }

}
