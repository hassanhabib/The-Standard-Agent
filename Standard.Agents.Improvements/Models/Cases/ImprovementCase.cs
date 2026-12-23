// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Cases;

/// <summary>
/// A prompt and what a good agent does with it, scored deterministically (SPEC.md §4.16). A case
/// passes when the run responded and every expectation it carries holds.
/// </summary>
/// <param name="Name">Unique across the development and the reserved sets together.</param>
/// <param name="Prompt">What the agent is asked.</param>
/// <param name="AnswerMustContain">Every one of these appears in the answer.</param>
/// <param name="AnswerMustNotContain">None of these appears in the answer.</param>
/// <param name="ExpectedTools">Exactly these tools ran, no more, no fewer; null checks nothing.</param>
public sealed record ImprovementCase(
    string Name,
    string Prompt,
    IReadOnlyList<string>? AnswerMustContain = null,
    IReadOnlyList<string>? AnswerMustNotContain = null,
    IReadOnlyList<string>? ExpectedTools = null);
