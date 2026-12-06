// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Models.Clients.Agents;

// The closed vocabulary of what the loop decided (SPEC.md §4.14.2). Closed on purpose: a consumer
// switches on these, and a kind added here is a reviewed model diff, never a sentence reworded.
public enum AgentSignalKind
{
    // Data: a source contributed to this turn's context.
    Recalled,

    // The gate let the request in.
    GateAccepted,

    // The gate refused it (SPEC.md §4.2).
    GateRefused,

    // Values were tokenized before the Brain saw them (SPEC.md §4.6).
    Redacted,

    // The judge approved the draft.
    JudgeAccepted,

    // The judge sent the draft back.
    JudgeRejected,

    // The draft failed its declared contract and is being revised (SPEC.md §4.2).
    ContractRejected,

    // The tools this turn offers the Brain, after selection.
    ToolsOffered,

    // A tool the Brain asked for was not allowed to run.
    ToolDenied,

    // An act is held for a person (SPEC.md §4.9).
    ApprovalRequired,

    // An act began.
    ToolStarted,

    // An act returned.
    ToolCompleted,

    // The run stopped at its budget (SPEC.md §4.10).
    BudgetExceeded,

    // The draft was neither a call nor an answer and is being revised (SPEC.md §6.2).
    NonDecision
}
