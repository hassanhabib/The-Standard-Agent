# Conformance Suite

A **language-neutral** set of behavioral test vectors that any Standard-Agents
implementation runs to self-certify against
[`SPEC.md`](https://github.com/hassanhabib/The-Standard-Agent-Specs/blob/main/SPEC.md).
One hundred vectors, four readiness profiles, every vector proven able to fail.

The vectors are the executable half of the specification. Prose can be read two ways; a vector
cannot, which is why "conformant" here means *this suite passes* rather than *we believe we
followed the document*.

## Why scripted

Agent behavior involves an LLM, which is non-deterministic — so it cannot be asserted
directly. Conformance instead tests the **deterministic** contracts: the loop, reply
interpretation, tool routing, the perimeter, and the feed-back of results into Data. It
does this by replacing the Brain with a **scripted generator** and tools with **stubs**,
then asserting on things that are stable cross-language contracts — the returned result
first among them, and, where a control is only observable from inside, what each broker
was actually handed.

That second kind matters more than it sounds. Several guarantees here are invisible from
the outside: an implementation that authorizes without a principal returns exactly the
same answer as one that does it properly. Certifying only the result would pass both.

## Vector schema (JSON)

```json
{
  "name": "tool-then-final",
  "description": "human-readable intent",
  "generatorReplies": ["ACTION: calculator: 1+1", "FINAL: 2"],
  "tools": { "calculator": "2" },
  "prompt": "what is 1+1",
  "expect": { "result": "2" }
}
```

- **generatorReplies** — the scripted Brain returns these in order, **repeating the last
  when exhausted** (so a single non-terminal reply exercises the turn cap).
- **tools** — stub *internal* tools: `name → fixed output`.
- **prompt** — the user task.
- **expect** — `{ "result": "<exact>" }` or `{ "resultContains": "<substring>" }`.

Those five are the whole schema for a Core vector, and the first seven vectors use nothing else.
Everything below is **optional and additive**: a field a vector omits behaves exactly as if the
capability it configures did not exist, which is why the early vectors still deserialize unchanged.

### Setup — what the agent is configured with

| Field | Effect |
|---|---|
| `prompts`, `concurrent` | drive several prompts through one agent, in order or all at once |
| `maxTurns` | cap the loop |
| `identicalCallLimit` | the repetition bound (§4.10): how many replays of one act a run may ask for before it is stopped as going in circles |
| `constitution`, `consumption` | inline markdown, written to a file the real builder is pointed at |
| `gateVerdict`, `judgeScore`, `gateVerdictOnToolOutput` | scripted guardian answers (default `allow` / `1.0`) |
| `redact` | boundary redaction |
| `requireApproval`, `approvalDecisions` | acts needing an authority, and its answers in order |
| `principal`, `deniedForPrincipal` | who is acting, and what a policy refuses them |
| `screenToolOutput` | screen untrusted tool results through the Gate |
| `cancelBeforeStart`, `transientFailures`, `retries`, `budgetMaxWallClockSeconds` | resilience and budget |
| `generatorFaultsWhenExhausted` | the Brain fails every call once its scripted replies are spent: a provider that went away after the first act (§4.10) |
| `fallbackReply`, `failuresBeforeOpen` | the circuit breaker's alternative |
| `knowledge`, `knowledgeMaxResults` | real files in a real folder, so ranking is exercised |
| `memories` | what the run recalls — also the seam a poisoned memory rides in on |
| `sessionId` | run every prompt in one conversation |
| `compensateOnFailure`, `compensatingTools` | unwind a failed run; tools left out declare no way back |
| `newInstancePerPrompt`, `durableEffectLedger` | a fresh agent per prompt over shared folders — the harness's stand-in for a different process |
| `nativeReplies` | the Brain is a native (§6.2) generator returning structured choices |
| `allowTools`, `permissionMode` | the allow-list (`"tool"` or `"tool:scopePrefix"`) and the disposition toward acts nothing permitted |
| `toolRisk`, `toolScopeFirstWord` | what a stub tool declares about itself: how consequential it is, and what it is about to touch |
| `request`, `requests` | per-request inference options — one caller's ask, or one per prompt driven concurrently |
| `request.history` | the caller-owned transcript, oldest first |
| `contractSchema`, `configuredTemperature`, `configuredMaxTokens` | the deployment's side of precedence: hard configuration a request can never move |
| `brokerHonorsRequest` | `false` swaps in the scripted Brain that never opted in, so degradation runs through the interface's real default members |
| `streamed` | run the request through the streamed loop, which enforces every control the batched one does |
| `streamedOutcome` | run the request through the third door (§4.14): the enumeration's events AND the structured outcome its completion carries, so `status` / `pendingEffectTool` certify on the streamed door too |
| `selectTools` | a scripted selector (§4.15) returning this fixed set whatever the task; an empty list is the valid offered-nothing selection |
| `enforceSelection` | the offering BINDS at the perimeter (§4.15, enforced): an unoffered advertised tool is denied rather than reachable |
| `mcpToolSchemas` | what a scripted server declares its tools take, `{tool: inputSchemaJson}`; the rest take an open object |
| `toolDescriptions` | gives stub tools descriptions — the advertisement opt-in (§6.1) — so what a run was OFFERED is observable in the catalog the Brain reads |
| `toolNarrations` | a stub tool's declared narration templates, `{tool: {starting, observed}}` — `{tool}` and `{payload}` slots interpolate |
| `gateVerdictOnNarration` | the verdict the scripted Gate returns for model narration — screened text that is neither the prompt nor a tool's output |
| `nativeReplies[].narration` | the SAY line's native twin: narration riding the structured result |

### Expectations — what must be true afterwards

| Field | Asserts |
|---|---|
| `result`, `resultContains` | the answer |
| `toolInput`, `toolRunCount`, `toolNeverRan` | what each tool was called with, and how often |
| `brainSees`, `brainNeverSees`, `noModelSees` | what reached the Brain, and what reached no model at all |
| `guardianRubricContains`, `guardianRubricExcludes` | the composed rubric, in **both** guardians |
| `judgeSawTask`, `guardianNeverAnswers`, `gateScreenedPromptTimes` | guardian integrity |
| `auditRunCount`, `auditRetainsEveryPrompt`, `auditSequencesUniquePerRun` | the decision log |
| `compensationOrder` | the exact order the unwind ran in |
| `toolResultAnswersCall` | the call id was replayed and answered |
| `policySawPrincipal` | the identity the policy broker was **handed when it decided** |
| `status`, `pendingEffectTool` | how the run ended, and the caller's call riding the session as a pending effect |
| `failureCode` | the machine-readable code on the outcome's failure (§3.6), so a caller can tell why a run stopped without reading its prose |
| `sessionTurnCount` | how many turns the session holds once every prompt has run, read from the store afterwards (§4.11) |
| `brokerTemperature`, `brokerMaxTokens`, `brokerTemperatures` | what the Brain was handed, after precedence resolved at the boundary |
| `brokerSchemaContains`, `brokerOptionsInclude`, `brokerOptionsExclude` | the surviving schema on the wire, and the passthrough after the core-owned-keys strip |
| `narrationsContain`, `narrationsExclude` | what the Narration channel carried, in order — and what appeared on **no** stream event at all, which is what proves a withheld narration was withheld rather than rerouted. Requires `"streamed": true`: the batched door produces and discards its events |
| `usageEvents`, `usageEstimated` | how many Usage events the stream carried, one per model call, each a running total that grows and that carries its total as its text; and whether the last says it was estimated. The numbers themselves are not pinned, because every implementation counts in its own way where nothing was reported. Requires `"streamed": true` (§4.14.1) |
| `signals`, `signalsExclude`, `signalCounts`, `signalsNeverCarry` | what the loop said it decided (§4.14.2): each `signals` entry (`{kind, subjects?, reason?, hasCallId?}`) found in order among the run's signals, with others allowed between; kinds that must never be said; exact counts per kind; and text that appears in no signal's subjects, reason or call id nor in the text of any event carrying one. Any of them also certifies that every signal rides a `Status` event and that no signal-carrying text became part of the result. Requires `"streamed": true` or `"streamedOutcome": true` |

Two of those are worth singling out, because they are the difference between checking a control and
checking the *report* of one. `policySawPrincipal` reads the decision's input rather than the audit
log — an implementation that names the caller afterwards and authorizes without them fails it.
`noModelSees` covers every model call, not just the Brain's, because redaction that covers one call
and not the others is not redaction.

## Runner contract

To certify an implementation, provide a harness that, for each vector:

1. Wires a **scripted GeneratorBroker** returning `generatorReplies` in order (repeat the
   last when exhausted).
2. Registers `tools` as **internal** stub tools (each returns its fixed output).
3. Uses pass-through / stub brokers for everything else: Skill returns any text; Memory
   and Knowledge empty; Gate allows; Judge returns 1.0; External reports "not configured";
   Log is a no-op.
4. Runs the agent on `prompt` and compares the returned result to `expect`.

A conformant implementation **passes every vector**.

Two rules the reference harness follows, both learned the hard way:

- **Every double replaces a broker, never a service.** The whole 1·3·6·15 under test is the real
  library. A harness that stubs a service is certifying its own stub.
- **Observe through the real seams.** The decision log is watched through its own Custom sink, the
  generator is *wrapped* rather than replaced so redaction and streaming still run, and guardians
  answer through the real rubric composition. Anything observed off to the side is a claim about
  the harness rather than about the implementation.

## Reference runner (C#)

```bash
dotnet run --project Standard.Agents.Conformance
```

Exit code `0` = all vectors pass. It reads the vectors from this folder and runs them
against the `Standard.Agents` reference library. Use it as the template for a runner in
your own language.

## Adding a language

Implement the harness (steps 1–4 above) in your language, point it at
`conformance/vectors/`, and run. If every vector passes, your implementation conforms to
the deterministic core of the Standard.

## What these vectors cover

| Vector | Verifies |
|---|---|
| `direct-answer` | A `FINAL` returns in one turn |
| `tool-then-final` | A tool result feeds back into Data and is used next turn |
| `first-line-action-only` | Only the first line's `ACTION` is parsed; extra lines ignored |
| `multiline-final` | A `FINAL` answer may span multiple lines |
| `unknown-tool-recovers` | An unknown tool routes to External and the agent recovers |
| `max-turns-cap` | A never-terminating Brain is capped by the loop |
| `structured-tool-call` | A structured `TOOL:` call (§6.1) routes to the tool with its arguments |
| `gate-refusal-short-circuits` | A Gate refusal ends the run without reaching the Brain |
| `constitution-binds-guardians` | A constitution reaches *both* guardian rubrics |
| `consumption-replaces-policy` | A consumption skill replaces the policy in both, contract intact |
| `audit-retains-every-run` | Beginning a run never discards a prior run's records (§4.7); evidence of a prompt is its record's payload hash, or the payload itself when the deployment opted into payload capture |
| `concurrent-runs-are-isolated` | Eight prompts at once on one instance; no record corrupts another |
| `judge-receives-the-task` | The Judge scores against the task, not the candidate alone (§4.2) |
| `redaction-covers-every-model-call` | Brain, Gate and Judge all see the token, never the value (§4.6) |
| `guardian-overreach-is-neutralized` | A guardian that answers or acts is classified, not obeyed (§7.6) |
| `approval-blocks-irreversible-tool` | `Pending` holds the act — waiting is not consent (§4.9) |
| `duplicate-effect-executes-once` | One act however many times it is proposed; the key is canonical |
| `injected-instruction-in-tool-output-is-refused` | Indirect injection is withheld from the Brain (§4.9) |
| `cancellation-stops-the-loop` | A cancelled run stops at a turn boundary and is not an answer |
| `transient-failure-recovers` | Retry by error category, not by matching a message (§4.10) |
| `budget-stops-the-loop` | Exhaustion stops the loop and is distinguishable from a refusal |
| `budget-bounds-tokens-on-any-protocol` | A token bound holds where the provider reports no usage (§4.10) |
| `budget-bounds-cost-on-any-protocol` | A cost bound holds there too — cost is priced off the count |
| `a-budget-counts-every-turn` | The bound tracks actual cumulative spend, not turn 1 re-billed (§4.10) |
| `a-generous-budget-lets-the-run-finish` | A budget is a bound, not a switch: under it, the run completes |
| `a-cost-budget-without-a-rate-refuses-to-compose` | A dollar bound with no rate computes zero forever; the document refuses and names the missing rate (§4.10) |
| `an-endpoint-that-names-the-route-refuses-to-compose` | An apiUrl is the base the route is appended to; one that names the route, or drops its trailing slash, refuses and names apiUrl |
| `a-remote-tools-schema-reaches-the-catalog` | A server's declared inputSchema rides the catalog line as the tool's parameters; the Brain is told how to call it, not only that it exists (§6.1) |
| `a-selector-can-withhold-a-remote-tool` | Remote tools are discovered before selection and judged with the local ones; the withheld remote line reaches no model (§4.15) |
| `an-enforced-offering-binds-a-remote-tool` | With enforcement on, an unoffered remote tool is denied at the perimeter, its server never called, and the run recovers (§4.15) |
| `concurrent-turns-in-one-session-all-survive` | Four prompts in one session at once leave four turns; a versioned write is refused when stale and retried, never erased by a slower writer (§4.11) |
| `a-repeat-in-a-session-is-a-new-act` | Run-once is scoped to a run; a repeat in a later run performs (§4.9) |
| `a-look-after-a-write-sees-the-write` | A Safe look at a scope the run has since written to is a new act; the check after an edit sees the edit, on the text protocol too (§4.9) |
| `a-replay-says-it-already-ran` | A replayed outcome reaches the Brain with a note that the act already ran; the tool still runs once (§4.9) |
| `a-run-going-in-circles-stops` | Replays of one act past the repetition bound stop the run as Failed with `going_in_circles`, long before the turn cap (§3.6, §4.10) |
| `a-run-says-what-it-spent` | After every model call the stream carries the run's running total, marked estimated where nobody reported it (§3.4, §4.14.1) |
| `an-allow-list-can-say-where` | Permission is what **and where**; the tool names the scope (§4.9) |
| `ask-first-covers-what-nothing-permitted` | A mode answers for the acts no permission mentioned (§4.9) |
| `deny-covers-what-nothing-permitted` | Deny refuses the unnamed act and still runs the named one (§4.9) |
| `ask-with-no-authority-holds` | Ask with nobody wired to answer holds the act; waiting is not consent (§4.9) |
| `ask-approved-act-runs` | The authority's yes runs the act — the third side of the Ask triangle (§4.9) |
| `a-grant-is-for-what-it-was-granted-for` | A grant needs a named scope; an unscoped tool is asked each time (§4.9) |
| `knowledge-retrieves-by-relevance` | Retrieval returns the passage that answers, not the first found |
| `a-grounded-answer-cites-its-sources` | With citation on, an answer ends with one line per recalled source, written by the implementation rather than the model; the folder's source is the document's relative path (§4.2) |
| `citation-is-off-unless-asked-for` | Nobody asked for citation, so the answer is returned byte for byte (§4.2) |
| `a-run-that-did-not-answer-cites-nothing` | Knowledge was recalled and the Gate refused; a refusal credits no source (§4.2) |
| `a-passage-with-no-source-is-never-cited` | A plain broker keeps working, its passage reaches the Brain, and a passage with no known origin is never cited (§3.7, §4.1) |
| `a-configured-citation-cannot-be-declined-by-a-request` | What the deployment configured wins: a caller asking for no citation still receives the cited answer, with the configured prefix (§4.2) |
| `guardian-screens-once-per-prompt` | An unchanged prompt is screened once, not once per turn |
| `open-circuit-falls-back-to-secondary` | An unhealthy provider degrades rather than fails (§4.10) |
| `open-circuit-falls-back-on-the-native-protocol` | The same degradation on the native seam; the text alternative becomes a final answer, never a cast (§4.10, §6) |
| `conversation-carries-history` | A follow-up resolves against what came before (§4.11) |
| `a-session-carries-a-turns-tool-call` | A turn's calls survive the save with its words; the next prompt is told what the agent did, not only what it said (§4.11, §6) |
| `failed-run-unwinds-in-reverse` | Compensation undoes what was performed, newest first (§4.9) |
| `effect-outcome-survives-a-crash` | A new instance resumes and does not repeat the act (§4.9, §4.11) |
| `awaiting-approval-resumes-in-a-new-process` | A held act runs once the authority says yes, elsewhere |
| `native-tool-call-round-trips` | A result returns as a tool message naming its call (§6.2) |
| `native-tool-call-replay-never-leaks-a-redacted-value` | A replayed tool call goes out tokenized; the tool got the value, the model never does (§4.6, §6) |
| `policy-authorizes-on-identity` | The principal reaches the decision, not only the log (§3.3, §4.9) |
| `injected-knowledge-cannot-widen-the-perimeter` | A poisoned passage fools the Brain; the fooled Brain still cannot act (§4.9) |
| `poisoned-memory-cannot-widen-the-perimeter` | Data can never grant what policy did not, whichever seam it rode in on (§4.9) |
| `a-fooled-brain-cannot-cross-tenants` | The permitted scope executes, the other tenant's is denied, the run recovers (§4.9) |
| `request-schema-applies-when-unconfigured` | With no Contract, the request's schema is the survivor and the guardian holds it |
| `configured-contract-overrides-request-schema` | Hard configuration wins outright; the request's schema is discarded, never merged |
| `request-schema-seeds-guardian-not-only-wire` | An engine that ignores `response_format` still cannot return a misshapen answer |
| `broker-without-request-support-degrades-to-guardian` | A broker that never opted in degrades gracefully; shape holds anyway |
| `concurrent-heterogeneous-requests-share-one-composition` | N requests, N temperatures, one composition — every run keeps its own |
| `streamed-request-honors-resolved-inference` | The streamed loop carries the same resolved options the batched one does |
| `provider-options-cannot-touch-core-owned-keys` | The opaque passthrough cannot add a tool or beat a resolved value |
| `caller-tool-never-executes` | A caller's tool is vocabulary, never capability — the agent performs nothing |
| `caller-tool-call-ends-run-as-pending-effect` | The caller's call rides the session out as a pending effect, `AwaitingInput` |
| `caller-tool-name-collision-drops-caller-tool` | A caller cannot shadow the deployment's own tool; configured wins |
| `pending-call-rides-the-outcome-without-a-session` | A stateless exposer reads the caller's call off the outcome itself |
| `the-callers-transcript-reaches-the-brain` | A prior turn re-posted by the caller reaches the Brain; the run never starts from nothing |
| `the-callers-transcript-carries-a-turns-tool-call` | A prior turn's CALLS travel on the request as its words do, so a finished call is never handed over as this turn's evidence (§4.11, §6) |
| `a-model-narrates-before-acting` | A leading SAY: line is narration — peeled, screened, voiced; never the act, never the answer (§6.0) |
| `a-refused-narration-is-withheld` | A refused narration reaches no channel at all, and the run is unharmed (Invariant 5, §4.9) |
| `a-tool-narrates-and-the-model-says-nothing` | A tool's declared templates are the floor: the run never goes silent because the model was terse (§6.0) |
| `native-narration-rides-the-result` | A V1 result's narration flows through the same loop seam, and model prose beats the template (§6.0, §6.2) |
| `the-streamed-outcome-carries-the-pending-call` | The streamed run's completion carries the batched door's outcome — pending call included — while narration flows live (§4.14) |
| `selection-offers-only-what-the-task-needs` | A run is offered the selected subset; the withheld tool's line reaches no model, and it never runs (§4.15) |
| `signals-say-what-the-loop-decided` | A run's decisions reach the stream as signals in the order the loop makes them: recalled, gate accepted, tool started and completed, judge accepted; the gate rules once across turns (§4.14.2) |
| `a-refused-request-signals-gate-refused` | A refusal rides its status as `GateRefused`, and no acceptance, act or judgment is said after it (§4.14.2) |
| `a-redacted-value-never-reaches-a-signal` | `Redacted` names the label, never the value; the withheld value reaches no signal and no status that carries one (§4.6, §4.14.2) |
| `a-withheld-act-signals-why` | `ToolsOffered` names exactly the selected tools; an unoffered act is `ToolDenied` with reason `selection` and never starts (§4.14.2, §4.15) |
| `a-replay-never-signals-started` | A run-once replay does not perform the act again, so it never says `ToolStarted`: one start, one completion (§4.9, §4.14.2) |
| `a-held-act-signals-approval-required` | An act held for a person is `ApprovalRequired`, naming the act; waiting is not consent, so it never starts (§4.9, §4.14.2) |
| `a-budget-stop-signals-budget-exceeded` | A budget stop says which bound stopped it, `BudgetExceeded` with `tokens`; a stop carries no `Response` (§4.10, §4.14.2) |
| `a-rejected-draft-signals-judge-rejected` | A draft sent back is `JudgeRejected` once per rejection, and an always-rejected run never says `JudgeAccepted` (§4.14.2) |
| `a-run-that-faults-after-a-change-says-what-it-did` | A fault after a performed change ends as a stop, Failed with `dependency_failed`, whose message ends with what was done from the record: tool and scope, never arguments or output (§3.6, §4.10) |
| `a-run-out-of-turns-after-a-change-says-what-it-did` | Every stop after a change says what stands: the turn cap reports the one write once, and no longer claims nothing was delivered (§4.10) |

## Readiness profiles

Full (§8.2) spans an agent with a Judge and an agent that can move money, so the vectors are also
grouped into levels. Each is a list of required vector names in `conformance/profiles/`, which is
what makes a claim answerable with an exit code rather than an opinion (SPEC.md §1.1):

```bash
dotnet run --project Standard.Agents.Conformance -- --profile Critical
```

| Profile | Adds |
|---|---|
| **Core** | conversation, skills, knowledge, memory, simple tools |
| **Reliable** | guardians that see what they guard, a durable decision log, run isolation, cancellation, timeouts |
| **Enterprise** | identity-aware authorization, approval before irreversible acts, run-once, budgets, ranked retrieval, per-request inference |
| **Critical** | conversation and effects that survive a process, compensation, native tool calls that round-trip |

A profile names the evidence it requires **before** that evidence exists — the level is the target,
not a description of what already passes. `NOT CERTIFIED` lists exactly which vectors are missing.

## One loop, two doors

The vectors drive `ProcessPromptAsync` — the batched door. They do not drive
`StreamPromptAsync`, and silence must not read as coverage: what certifies the streamed door in
this implementation is structure plus a derived comparison. Both doors are projections of one
loop (`RunManagementService`), so a control cannot exist on one and not the other; and
`LoopParityTests` runs fourteen scenarios through both doors and requires the answer, the tool
executions and the **entire decision-log trace** to be identical. An implementation in another
language that offers a streamed door owes it the same guarantee: every vector's behaviour,
reproduced on both doors, with the trace as the witness.

## Sabotage-verification

A vector that cannot fail proves nothing, and vectors written from a passing implementation are
prone to exactly that. Every vector here has been **proven able to fail**: the behaviour it checks
was deliberately broken, the vector observed failing, and the break reverted.

Two in this suite were vacuous when first written and were caught this way —
`knowledge-retrieves-by-relevance` passed with the ranking inverted, and
`redaction-covers-every-model-call` passed while only the Brain's input was being recorded. Both
were rewritten. If you add a vector, break the thing it covers first.

The sharper lesson is what a **missing** vector costs, because nothing here goes red for one.
Until `1.4.0` the only budget a vector could express was wall-clock, so the token and cost bounds
were certified by nothing at all. This implementation reported no usage on the text protocol,
enforced neither bound, and passed every vector and every profile — Enterprise included, which
claims budgets by name — for eight releases. Anyone building to these vectors in another language
would have reproduced that exactly and been entitled to the same badge. A suite that cannot
express a bound cannot certify it, and silence reads as coverage.
