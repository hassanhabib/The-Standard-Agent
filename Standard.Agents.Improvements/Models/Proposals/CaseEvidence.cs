// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Models.Orchestrations.Agents;

namespace Standard.Agents.Improvements.Models.Proposals;

/// <summary>
/// One development case the parent failed, as the improver is shown it: the prompt, what the
/// agent answered, how the run ended, which tools it called and what it expected.
/// </summary>
public sealed record CaseEvidence(
    string CaseName,
    string Prompt,
    string Answer,
    AgentStatus Status,
    IReadOnlyList<string> ToolCalls,
    int FailedCalls,
    IReadOnlyList<string> AnswerMustContain,
    IReadOnlyList<string> AnswerMustNotContain,
    IReadOnlyList<string>? ExpectedTools);
