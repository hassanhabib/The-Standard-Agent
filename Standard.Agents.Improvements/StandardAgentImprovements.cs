// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Runtime.CompilerServices;
using Standard.Agents.Improvements;
using Standard.Agents.Improvements.Brokers.Evaluations;
using Standard.Agents.Improvements.Brokers.Proposals;
using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Improvements;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents;

/// <summary>
/// Self-improvement as part of the agent (SPEC.md §4.16): give it practice and an exam, and ask
/// it to improve.
/// <code>
/// var agent = new StandardAgent()
///     .Brain(url, key, "LLooMA2.0")
///     .Skills("skills")
///     .Practice("cases/practice")   // what it learns from
///     .Exam("cases/exam");          // what it never sees while learning
///
/// Improvement improvement = await agent.RecursiveImproveAsync(rounds: 3);
/// await improvement.SaveAsync();
/// </code>
/// </summary>
public static class StandardAgentImprovements
{
    private static readonly ConditionalWeakTable<StandardAgent, Classroom> classrooms = new();

    /// <summary>
    /// The cases the agent learns from: a folder of case documents, resolved like
    /// <see cref="StandardAgent.Skills"/> against the build output. Each round it reads what it
    /// got wrong here and rewrites its own skills.
    /// </summary>
    public static StandardAgent Practice(this StandardAgent agent, string folder)
    {
        classrooms.GetOrCreateValue(agent).Practice = Resolve(folder);

        return agent;
    }

    /// <summary>
    /// The cases the agent is tested on and never sees while it learns, resolved the same way.
    /// The agent keeps what it learned only when it does better here than before.
    /// </summary>
    public static StandardAgent Exam(this StandardAgent agent, string folder)
    {
        classrooms.GetOrCreateValue(agent).Exam = Resolve(folder);

        return agent;
    }

    /// <summary>
    /// The agent improves itself. Each round it studies its practice failures, rewrites its own
    /// skills (and may rewrite how it improves), and the change is kept only if it does better on
    /// every practice run. Each kept version runs the next round. At the end it sits the exam:
    /// only if it does better there than it did before does this agent switch to its improved
    /// skills. Its brain, tools, guardians and limits never change, and nothing is written to disk
    /// until <see cref="Improvement.SaveAsync(CancellationToken)"/>.
    /// </summary>
    /// <param name="agent">The agent; it must read its skills from a folder.</param>
    /// <param name="rounds">How many times it tries to improve.</param>
    /// <param name="cancellationToken">Stops the improvement; the agent is left as it was.</param>
    public static async ValueTask<Improvement> RecursiveImproveAsync(
        this StandardAgent agent,
        int rounds = 3,
        CancellationToken cancellationToken = default)
    {
        Classroom classroom = Validate(agent, rounds);
        IReadOnlyList<string> ownFolders = agent.SkillFolders;
        ImprovementVersion first = SelfVersion.From(agent);

        ImprovementReport report = await new StandardImprovement()
            .Agent(first)
            .DevelopmentCases(classroom.Practice!)
            .ReservedCases(classroom.Exam!)
            .Mutable(SelfVersion.SkillsEntry)
            .UseEvaluator(new SelfEvaluationBroker(agent))
            .UseImprover(new AgentProposalBroker(agent.BrainOnly))
            .Limits(new ImprovementLimits
            {
                MaxAttempts = rounds,
                MaxVersion = rounds + 1,
                MaxConsecutiveWithoutAcceptance = rounds
            })
            .RunAsync(cancellationToken);

        bool improved = report.FinalComparison is { Confirmed: true };

        if (improved)
        {
            ImprovementVersion last = report.Versions[^1];

            string adopted = Path.Combine(
                Path.GetTempPath(), "standard-agents-improvement", "adopted", last.Identity);

            agent.ReplaceSkillFolders(SelfVersion.Write(last, adopted), agent.MemoryDisabled);
        }

        return new Improvement(report, improved, ownFolders);
    }

    private static Classroom Validate(StandardAgent agent, int rounds)
    {
        ArgumentNullException.ThrowIfNull(agent);

        if (rounds < 1)
        {
            throw new InvalidImprovementCoordinationException(
                message: "An agent improves in at least one round.");
        }

        if (agent.SkillFolders.Count == 0)
        {
            throw new InvalidImprovementCoordinationException(
                message: "This agent has no skills folder to rewrite. Give it one with .Skills(\"skills\").");
        }

        if (classrooms.TryGetValue(agent, out Classroom? classroom) is false
            || classroom.Practice is null)
        {
            throw new InvalidImprovementCoordinationException(
                message: "An agent learns from practice. Give it some with .Practice(\"cases/practice\").");
        }

        if (classroom.Exam is null)
        {
            throw new InvalidImprovementCoordinationException(
                message: "An agent keeps what it learned only after an exam it never saw. "
                    + "Give it one with .Exam(\"cases/exam\").");
        }

        foreach (string folder in new[] { classroom.Practice, classroom.Exam })
        {
            if (Directory.Exists(folder) is false)
            {
                throw new InvalidImprovementCoordinationException(
                    message: $"There is no folder at {folder}. Case files must be copied to the build output, like skills.");
            }
        }

        return classroom;
    }

    private static string Resolve(string folder) =>
        Path.Combine(AppContext.BaseDirectory, folder);

    private sealed class Classroom
    {
        public string? Practice { get; set; }

        public string? Exam { get; set; }
    }
}
