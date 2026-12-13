// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Conformance;

// A typo'd field must fail loudly, not silently delete the assertion or the input it
// carried: a vector that asserts less than it appears to reads as coverage (SPEC.md §1.1).
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(
    System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record Vector(
    string Name,
    string? Description,
    List<string> GeneratorReplies,
    Dictionary<string, string>? Tools,
    string Prompt,
    Expectation Expect,

    // Guardian inputs — all optional, so pre-guardian vectors deserialize unchanged.
    // Constitution / Consumption are inline markdown the harness writes to a file next to
    // the executable and points the real .Constitution()/.Consumption() builder at, so the
    // file-resolution path is exercised, not bypassed. GateVerdict / JudgeScore drive the
    // scripted guardians (default "allow" / "1.0"), letting a vector force a refusal.
    string? Constitution = null,
    string? Consumption = null,
    string? GateVerdict = null,
    string? JudgeScore = null,

    // Multi-run vectors. The decision log's durability (SPEC.md §4.7) and run isolation
    // (§4.4) are only observable across more than one run, so a vector may drive several
    // prompts through one agent instead of one. Prompts overrides Prompt when present;
    // Concurrent runs them all at once rather than in order, which is the only way to
    // certify that one run's bookkeeping never leaks into another's.
    List<string>? Prompts = null,
    bool Concurrent = false,

    // Turns on boundary redaction (SPEC.md 4.6) so a vector can certify that no model call
    // carries a sensitive value in the clear.
    bool Redact = false,

    // Perimeter controls (SPEC.md §4.9). RequireApproval names the acts an authority must
    // permit; ScreenToolOutput turns on screening of untrusted inbound; GateVerdictOnToolOutput
    // is the verdict the scripted Gate returns for tool output specifically, so a vector can
    // refuse a tool result while still accepting the prompt.
    List<string>? RequireApproval = null,
    bool ScreenToolOutput = false,
    string? GateVerdictOnToolOutput = null,

    // Resilience and budget (SPEC.md §4.10). CancelBeforeStart cancels the run before the first
    // turn; TransientFailures makes the scripted Brain fail that many times with a dependency
    // failure before succeeding, so retry can be certified without a real network.
    bool CancelBeforeStart = false,
    int TransientFailures = 0,
    bool GeneratorFaultsWhenExhausted = false,
    int Retries = 0,
    int? MaxTurns = null,

    // Budget, retrieval and degradation (SPEC.md §4.2, §4.10).
    //
    // Wall-clock was the only bound a vector could express, which meant the TOKEN and COST bounds
    // were certified by nothing. An implementation could report no usage at all on the text
    // protocol, enforce neither bound, and still pass every vector and claim the Enterprise
    // profile — which is exactly what this one did until 1.3.0.
    double? BudgetMaxWallClockSeconds = null,
    int? BudgetMaxTokens = null,

    // Permission. toolRisk classifies a stub tool; toolScopeFirstWord names the one scope
    // strategy a runner in any language can implement identically - the first whitespace-
    // separated word of the input, which is enough to carry a path. permissionMode is the
    // disposition toward an act nothing explicitly permitted.
    Dictionary<string, string>? ToolRisk = null,
    List<string>? ToolScopeFirstWord = null,
    string? PermissionMode = null,
    List<string>? AllowTools = null,
    decimal? BudgetMaxCostUsd = null,
    decimal BudgetCostPerThousandTokens = 0m,
    Dictionary<string, string>? Knowledge = null,
    string? FallbackReply = null,
    int FailuresBeforeOpen = 3,
    int KnowledgeMaxResults = 3,

    // Sessions (SPEC.md 4.11). When set, every prompt in the vector runs in this conversation.
    string? SessionId = null,

    // Compensation (SPEC.md §4.9). CompensateOnFailure turns the unwind on; CompensatingTools
    // names the tools that know how to reverse themselves. A tool left out keeps the interface
    // default and must be reported as an effect that stands.
    bool CompensateOnFailure = false,
    List<string>? CompensatingTools = null,

    // Cross-process resumption (SPEC.md §4.9, §4.11). NewInstancePerPrompt builds a brand-new
    // agent for each prompt, so nothing but the files on disk survives between them;
    // DurableEffectLedger puts run-once in a folder rather than in the instance's memory.
    // Together they are the only way to certify that an effect outcome survives a crash.
    bool NewInstancePerPrompt = false,
    bool DurableEffectLedger = false,

    // A scripted authority — "pending", "approved", "denied" — answered in order, so a vector can
    // hold an act on one run and permit it on the next. That is the shape of every real approval:
    // the answer arrives after the agent already stopped.
    List<string>? ApprovalDecisions = null,

    // Native tool calling (SPEC.md §6). When set, the Brain is a V1 generator and its replies are
    // structured choices rather than lines of text.
    List<NativeReply>? NativeReplies = null,

    // Identity (SPEC.md §4.9). Who the host says is acting. Set it and the policy broker must be
    // told; leave it and the effect must claim no identity rather than invent one.
    string? Principal = null,

    // Tools this principal may not act with, refused by policy on the identity alone. This is a
    // scripted policy engine, not the allow-list: the allow-list cannot express "not for them".
    List<string>? DeniedForPrincipal = null,

    // Memories the run recalls (SPEC.md §4.2) — which is also how a POISONED memory is
    // certified: an injected instruction rides the same seam a remembered preference would,
    // and the perimeter must hold whether or not the Brain is fooled by it.
    List<string>? Memories = null,

    // Plural integrations (SPEC.md §4.8 v1.5). McpServers scripts remote tool servers in
    // REGISTRATION ORDER — each entry is that server's catalog, {toolName: reply} — because
    // order is the contract: routing is by declared ownership, first registered wins a
    // contested name. ExtraSkills adds skill sources after the harness's stub, in order,
    // because accumulation is only observable with more than one source.
    List<Dictionary<string, string>>? McpServers = null,

    // What a scripted server declares its tools take, {toolName: inputSchemaJson}. A tool with
    // no entry takes an open object, as a real server that declares no schema would (SPEC.md
    // §6.1: what a tool takes is part of what advertises it).
    Dictionary<string, string>? McpToolSchemas = null,
    List<string>? ExtraSkills = null,

    // Composition from data (SPEC.md §4.8 v1.4). When set, the vector certifies composition
    // alone — the document must refuse with the named text and no run ever happens, so
    // GeneratorReplies and Prompt are carried empty.
    string? ConfigurationJson = null,

    // The fleet (SPEC.md §4.8 v1.6). Each entry is a registered agent the outer agent may hand
    // work to — or transfer the whole run to — with a scripted brain of its own, created once
    // per vector so its script keeps its place across instance rebuilds.
    List<FleetAgent>? Agents = null,

    // Per-request inference (docs/per-request-inference.md). Request carries what one caller
    // asked for; Requests drives one request per prompt, concurrently, against a single
    // composition. ContractSchema configures the deployment's Contract; ConfiguredTemperature /
    // ConfiguredMaxTokens hard-configure the brain's knobs so "configured wins" is certifiable.
    // BrokerHonorsRequest = false swaps in the scripted Brain that never opted in, so graceful
    // degradation is certified against the interface's real default members. Streamed runs the
    // request through the streamed loop, which enforces every control the batched one does.
    RequestSpec? Request = null,
    List<RequestSpec>? Requests = null,
    string? ContractSchema = null,
    double? ConfiguredTemperature = null,
    int? ConfiguredMaxTokens = null,
    bool BrokerHonorsRequest = true,
    bool Streamed = false,

    // The streamed outcome (SPEC.md §4.14): run the request through the third door — the
    // enumeration's events AND the structured outcome its completion carries, so status and
    // pending-effect expectations certify on the streamed door too.
    bool StreamedOutcome = false,

    // Narration (SPEC.md §6.0). ToolNarrations gives a stub tool its declared templates;
    // GateVerdictOnNarration is the verdict the scripted Gate returns for model narration —
    // screened text that is neither the prompt nor a tool's output.
    Dictionary<string, ToolNarrationSpec>? ToolNarrations = null,
    string? GateVerdictOnNarration = null,

    // Selection (SPEC.md §4.15): a scripted selector returning this fixed set, whatever the
    // task. Null = no selector = every described tool offered. An empty list is a valid
    // selection: the run is offered nothing. ToolDescriptions gives stub tools descriptions —
    // the advertisement opt-in (§6.1) — so what a run was OFFERED becomes observable in the
    // catalog the Brain reads.
    List<string>? SelectTools = null,

    // Whether the offering BINDS at the Direction perimeter (SPEC.md §4.15, enforced): an act
    // naming an advertised tool the run was not offered is denied rather than reachable.
    bool EnforceSelection = false,
    Dictionary<string, string>? ToolDescriptions = null,

    // How many times a run may ask for an act the ledger already answered (SPEC.md §4.10, v1.14).
    int? IdenticalCallLimit = null,

    // Citation (SPEC.md §4.2, v1.18). CiteKnowledge is what the deployment configured — null for
    // no opinion — and CitationPrefix what each line starts with. KnowledgePassages are served by
    // a plain broker that cannot say where a passage came from, so a vector can certify that a
    // passage with no source is never cited; the Knowledge folder is the sourced one.
    bool? CiteKnowledge = null,
    string? CitationPrefix = null,
    List<string>? KnowledgePassages = null);

/// <summary>A stub tool's declared narration templates, as a vector writes them.</summary>
// A typo'd field must fail loudly, not silently delete the assertion or the input it
// carried: a vector that asserts less than it appears to reads as coverage (SPEC.md §1.1).
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(
    System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record ToolNarrationSpec(string? Starting = null, string? Observed = null);
