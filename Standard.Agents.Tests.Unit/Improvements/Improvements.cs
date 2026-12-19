// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Models.Orchestrations.Agents;

namespace Standard.Agents.Tests.Unit.Improvements;

// What the self-improvement tests build from: a small agent as data, cases, and evaluations
// written out run by run so a test reads as the table it is about.
internal static class Improvements
{
    public const string Document =
        """{ "name": "desk", "brain": { "apiUrl": "http://localhost:11434/v1/", "model": "LLooMA2.0" }, "skills": "skills", "constitution": "law/constitution.md", "maxTurns": 4, "budget": { "maxTokens": 1000 }, "allowTools": ["calculator"], "requireApproval": ["refund"] }""";

    public static ImprovementVersion Version(
        string name = "V1",
        string document = Document,
        params (string Path, string Content)[] files) =>
        new(
            name,
            Parent: null,
            document,
            (files.Length == 0
                ? [("skills/answer.md", "Answer briefly."), ("law/constitution.md", "Never lie.")]
                : files)
                .ToDictionary(file => file.Path, file => file.Content));

    public static ImprovementCase Case(string name, params string[] mustContain) =>
        new(name, Prompt: $"prompt for {name}", AnswerMustContain: mustContain);

    public static CaseObservation Answered(string answer, double seconds = 1, int tokens = 100) =>
        new(answer, AgentStatus.Responded, TimeSpan.FromSeconds(seconds), tokens, [], FailedCalls: 0);

    // One evaluation from a table: each run is a list of (case, passed, seconds, tokens).
    public static Evaluation Evaluation(
        string version,
        params (string Case, bool Passed, double Seconds, int Tokens)[][] runs) =>
        new(
            version,
            Identity: version,
            [.. runs.Select(run => new EvaluationRun(
                [.. run.Select(caseRun => new CaseRun(
                    caseRun.Case,
                    caseRun.Passed,
                    Answered("answer", caseRun.Seconds, caseRun.Tokens)))]))]);
}
