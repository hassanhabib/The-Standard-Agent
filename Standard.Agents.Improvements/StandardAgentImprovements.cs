// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Globalization;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements;
using Standard.Agents.Improvements.Brokers.Codes;
using Standard.Agents.Improvements.Brokers.Evaluations;
using Standard.Agents.Improvements.Brokers.Proposals;
using Standard.Agents.Improvements.Brokers.Sandboxes;
using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Improvements;
using Standard.Agents.Improvements.Models.Steps;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Foundations.Codes;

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
    /// The agent's own code, which it may rewrite (SPEC.md §4.17): a folder of C# files, resolved
    /// like <see cref="StandardAgent.Skills"/>. Each public static class with a
    /// <c>Run(string)</c> is one of its tools. The code never runs in this process: every call
    /// goes to a sandbox with no keys, no files and no reach beyond text, numbers and its own data.
    /// </summary>
    public static StandardAgent Code(this StandardAgent agent, string folder)
    {
        Classroom classroom = classrooms.GetOrCreateValue(agent);
        classroom.CodeFolder = Resolve(folder);

        return Wear(agent, classroom);
    }

    /// <summary>
    /// The agent's own data files, which its code reads by name and which it may rewrite: rates,
    /// tables, settings, anything static. Resolved like <see cref="StandardAgent.Skills"/>.
    /// </summary>
    public static StandardAgent Data(this StandardAgent agent, string folder)
    {
        Classroom classroom = classrooms.GetOrCreateValue(agent);
        classroom.DataFolder = Resolve(folder);

        return Wear(agent, classroom);
    }

    /// <summary>
    /// The other models the agent may swap its brain for, on the endpoint and key its
    /// <see cref="StandardAgent.Brain"/> already uses. It chooses from this list and cannot add to it.
    /// </summary>
    public static StandardAgent Brains(this StandardAgent agent, params string[] models)
    {
        classrooms.GetOrCreateValue(agent).Models = [.. models];

        return agent;
    }

    /// <summary>Keeps every version of the agent on disk, a folder per improvement, with its log.</summary>
    public static StandardAgent Versions(this StandardAgent agent, string folder)
    {
        classrooms.GetOrCreateValue(agent).VersionsFolder = Path.GetFullPath(folder);

        return agent;
    }

    /// <summary>Watch the improvement as it happens: each case, change, promotion and rollback.</summary>
    public static StandardAgent OnStep(this StandardAgent agent, Action<ImprovementStep> step)
    {
        classrooms.GetOrCreateValue(agent).OnStep = step;

        return agent;
    }

    /// <summary>The version the agent runs now: <c>V1</c> until an improvement is adopted.</summary>
    public static string Version(this StandardAgent agent)
    {
        Classroom classroom = classrooms.GetOrCreateValue(agent);

        return classroom.Lineage.Count == 0 ? "V1" : classroom.Lineage[classroom.Current].Name;
    }

    /// <summary>
    /// The agent goes back to a version it was before: the one before this, or the one named.
    /// Its skills, its code, its data and its brain all go back together.
    /// </summary>
    /// <returns>The version it runs now.</returns>
    public static string Revert(this StandardAgent agent, string? version = null)
    {
        Classroom classroom = classrooms.GetOrCreateValue(agent);

        int target = version is null
            ? classroom.Current - 1
            : classroom.Lineage.FindIndex(worn => worn.Name == version);

        if (target < 0 || target >= classroom.Lineage.Count)
        {
            throw new InvalidImprovementCoordinationException(
                message: version is null
                    ? $"The agent runs {agent.Version()} and has no version before it."
                    : $"The agent was never {version}.");
        }

        agent.Reshape(classroom.Lineage[target].Shape);
        classroom.Current = target;

        return classroom.Lineage[target].Name;
    }

    /// <summary>
    /// The agent improves itself. Each round it studies its practice failures and rewrites one
    /// thing about itself, in whichever natures the host gave it to rewrite: its skills, its data,
    /// its own code, its brain. The new version runs in a sandbox and is kept only if it beats the
    /// version before it on every practice run; otherwise the agent is back on that version. Each
    /// kept version runs the next round. At the end it sits the exam, and only if it does better
    /// there than it did at the start does it become its last version. What judges it (the cases,
    /// the rule, the guardians, the limits) is never within its reach, and nothing is written over
    /// the host's files until <see cref="Improvement.SaveAsync(CancellationToken)"/>.
    /// </summary>
    /// <param name="agent">The agent.</param>
    /// <param name="rounds">How many times it tries to improve.</param>
    /// <param name="cancellationToken">Stops the improvement; the agent is left as it was.</param>
    public static ValueTask<Improvement> RecursiveImproveAsync(
        this StandardAgent agent,
        int rounds = 3,
        CancellationToken cancellationToken = default) =>
        ImproveAsync(agent, [.. Enumerable.Repeat(Nature.All, Math.Max(rounds, 0))], cancellationToken);

    /// <summary>
    /// The same, saying which natures each round opens:
    /// <c>agent.RecursiveImproveAsync(Nature.Data, Nature.Code, Nature.Brain)</c> is three rounds.
    /// </summary>
    public static ValueTask<Improvement> RecursiveImproveAsync(
        this StandardAgent agent,
        Nature round,
        params Nature[] more) =>
        ImproveAsync(agent, [round, .. more], CancellationToken.None);

    /// <summary>The same, with a token that stops it.</summary>
    public static ValueTask<Improvement> RecursiveImproveAsync(
        this StandardAgent agent,
        IReadOnlyList<Nature> rounds,
        CancellationToken cancellationToken) =>
        ImproveAsync(agent, rounds, cancellationToken);

    private static async ValueTask<Improvement> ImproveAsync(
        StandardAgent agent,
        IReadOnlyList<Nature> rounds,
        CancellationToken cancellationToken)
    {
        Classroom classroom = Validate(agent, rounds.Count);
        ImprovementVersion first = SelfVersion.From(agent, classroom.Source);
        IReadOnlyList<string>[] opened = [.. rounds.Select(round => Opened(round, first))];
        IReadOnlyList<string> ownFolders = agent.SkillFolders;
        AgentShape ownShape = agent.Shape;
        SelfComposer composer = Composer(agent);
        IReadOnlyList<ImprovementCase> exam = StandardImprovement.LoadCases(classroom.Exam!);

        // The first version's own code is held to the same rules before anything is spent on it.
        await composer.ShapeAsync(first, Path.GetTempPath(), memoryDisabled: true, cancellationToken);

        Action<ImprovementStep> report = classroom.OnStep ?? (_ => { });

        var reporter = new StepReporter(
            new SelfEvaluationBroker(agent, composer),
            new AgentProposalBroker(agent.BrainOnly),
            [.. exam.Select(examCase => examCase.Name)],
            report);

        StandardImprovement improvement = new StandardImprovement()
            .Agent(first)
            .DevelopmentCases(classroom.Practice!)
            .ReservedCases(exam)
            .Mutable([.. opened.SelectMany(entries => entries).Distinct()])
            .Rounds(opened)
            .ReservedToolNames(agent.HostToolNames)
            .UseEvaluator(reporter)
            .UseImprover(reporter)
            .OnAttempt(record => report(Decided(record)))
            .Limits(new ImprovementLimits
            {
                MaxAttempts = rounds.Count,
                MaxVersion = rounds.Count + 1,
                MaxConsecutiveWithoutAcceptance = rounds.Count
            });

        if (classroom.VersionsFolder is string versions)
        {
            improvement.WorkIn(Path.Combine(
                versions, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)));
        }

        ImprovementReport outcome = await improvement.RunAsync(cancellationToken);
        bool improved = outcome.FinalComparison is { Confirmed: true };

        if (improved)
        {
            await AdoptAsync(agent, classroom, composer, outcome.Versions, ownShape, cancellationToken);
        }

        if (outcome.FinalComparison is FinalComparison comparison)
        {
            report(new ImprovementStep(
                improved ? ImprovementStepKind.Adopted : ImprovementStepKind.Reverted,
                improved ? outcome.Versions[^1].Name : outcome.Versions[0].Name,
                $"Exam: {comparison.First.HeldCases.Count} of {exam.Count} before, "
                    + $"{comparison.Last.HeldCases.Count} of {exam.Count} after"));
        }

        return new Improvement(outcome, improved, ownFolders, classroom.Source);
    }

    // The agent becomes its last version, and can go back to any it was on the way.
    private static async ValueTask AdoptAsync(
        StandardAgent agent,
        Classroom classroom,
        SelfComposer composer,
        IReadOnlyList<ImprovementVersion> versions,
        AgentShape ownShape,
        CancellationToken cancellationToken)
    {
        List<WornVersion> lineage = [new WornVersion(versions[0].Name, ownShape)];

        foreach (ImprovementVersion version in versions.Skip(1))
        {
            string root = Path.Combine(
                Path.GetTempPath(), "standard-agents-improvement", "adopted", version.Identity);

            SelfVersion.Write(version, root);

            lineage.Add(new WornVersion(
                version.Name,
                await composer.ShapeAsync(version, root, ownShape.MemoryDisabled, cancellationToken)));
        }

        agent.Reshape(lineage[^1].Shape);
        classroom.Lineage = lineage;
        classroom.Current = lineage.Count - 1;
    }

    private static ImprovementStep Decided(AttemptRecord record) =>
        record.Decision == AttemptDecision.Accepted
            ? new ImprovementStep(ImprovementStepKind.Promoted, record.Accepted!, record.Evidence)
            : new ImprovementStep(
                ImprovementStepKind.RolledBack, record.Parent, $"{record.Decision}: {record.Evidence}");

    // The agent runs the code it was given from the moment it is given it, improved or not.
    private static StandardAgent Wear(StandardAgent agent, Classroom classroom)
    {
        if (classroom.CodeFolder is null)
        {
            return agent;
        }

        ImprovementVersion current = SelfVersion.From(agent, classroom.Source);

        AgentShape shape = Composer(agent)
            .ShapeAsync(current, Path.GetTempPath(), agent.MemoryDisabled, CancellationToken.None)
            .AsTask().GetAwaiter().GetResult();

        return agent.Reshape(agent.Shape with { CodeTools = shape.CodeTools });
    }

    private static SelfComposer Composer(StandardAgent agent) =>
        new(
            new CodeService(
                new RoslynCodeBroker(),
                new LoggingBroker(NullLogger<LoggingBroker>.Instance),
                agent.HostToolNames),
            new ProcessSandboxBroker());

    private static IReadOnlyList<string> Opened(Nature round, ImprovementVersion first)
    {
        IReadOnlyList<string> entries = SelfVersion.EntriesOf(round, first);

        return entries.Count > 0
            ? entries
            : throw new InvalidImprovementCoordinationException(
                message: $"A round opens {round}, and the agent was given none to rewrite. "
                    + "Give it some with .Skills, .Data, .Code or .Brains.");
    }

    private static Classroom Validate(StandardAgent agent, int rounds)
    {
        ArgumentNullException.ThrowIfNull(agent);

        if (rounds < 1)
        {
            throw new InvalidImprovementCoordinationException(
                message: "An agent improves in at least one round.");
        }

        Classroom classroom = classrooms.GetOrCreateValue(agent);

        if (agent.SkillFolders.Count == 0 && classroom is { CodeFolder: null, DataFolder: null, Models.Count: 0 })
        {
            throw new InvalidImprovementCoordinationException(
                message: "This agent has no skills folder to rewrite. Give it one with .Skills(\"skills\").");
        }

        if (classroom.Models.Count > 0 && agent.BrainModel is null)
        {
            throw new InvalidImprovementCoordinationException(
                message: "An agent swaps its brain on one endpoint. Give it that with .Brain(url, key, model).");
        }

        if (classroom.Practice is null)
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

    private sealed record WornVersion(string Name, AgentShape Shape);

    private sealed class Classroom
    {
        public string? Practice { get; set; }

        public string? Exam { get; set; }

        public string? CodeFolder { get; set; }

        public string? DataFolder { get; set; }

        public IReadOnlyList<string> Models { get; set; } = [];

        public string? VersionsFolder { get; set; }

        public Action<ImprovementStep>? OnStep { get; set; }

        // Every version the agent has been since it last improved, V1 first, and which it is now.
        public List<WornVersion> Lineage { get; set; } = [];

        public int Current { get; set; }

        public SelfSource Source => new(CodeFolder, DataFolder, Models);
    }
}
