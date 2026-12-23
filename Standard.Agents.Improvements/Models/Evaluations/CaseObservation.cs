// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Models.Orchestrations.Agents;

namespace Standard.Agents.Improvements.Models.Evaluations;

/// <summary>
/// What one run of one case did, before it is scored: the answer, how it ended, and what it
/// cost. Retries and failed calls are counted here, never discarded (SPEC.md §4.16).
/// </summary>
public sealed record CaseObservation(
    string Answer,
    AgentStatus Status,
    TimeSpan Elapsed,
    int Tokens,
    IReadOnlyList<string> ToolCalls,
    int FailedCalls);
