// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging.Abstractions;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Brokers.Times;
using Standard.Agents.Improvements.Brokers.Codes;
using Standard.Agents.Improvements.Brokers.Evaluations;
using Standard.Agents.Improvements.Brokers.ExperimentLogs;
using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Brokers.Proposals;
using Standard.Agents.Improvements.Brokers.RequiredTests;
using Standard.Agents.Improvements.Brokers.Snapshots;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Improvements;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Coordinations.Improvements;
using Standard.Agents.Improvements.Services.Foundations.Acceptances;
using Standard.Agents.Improvements.Services.Foundations.Codes;
using Standard.Agents.Improvements.Services.Foundations.Evaluations;
using Standard.Agents.Improvements.Services.Foundations.ExperimentLogs;
using Standard.Agents.Improvements.Services.Foundations.Proposals;
using Standard.Agents.Improvements.Services.Foundations.RequiredTests;
using Standard.Agents.Improvements.Services.Foundations.Snapshots;
using Standard.Agents.Improvements.Services.Orchestrations.Assessments;
using Standard.Agents.Improvements.Services.Orchestrations.Candidates;
using Standard.Agents.Improvements.Services.Orchestrations.Histories;

namespace Standard.Agents.Improvements;

/// <summary>
/// Recursive self-improvement for an agent (SPEC.md §4.16). Give it the agent as data (a folder
/// holding <c>agent.json</c> and the files it names), development cases and reserved cases; it
/// evaluates the agent, has the agent propose one change to itself, keeps the change only when
/// the acceptance rule says the agent got better, and repeats from the accepted version, whose
/// improver skills are part of what it may change. It deploys nothing: it returns versions and a
/// report.
/// </summary>
public sealed class StandardImprovement
{
    private const string ImproverSkill = "improver/improve.md";

    private static readonly JsonSerializerOptions caseOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private ImprovementVersion? first;
    private List<ImprovementCase> developmentCases = [];
    private List<ImprovementCase> reservedCases = [];
    private ImprovementLimits limits = new();
    private IReadOnlyList<string> mutableEntries = VersionSurface.MutableEntries;
    private IReadOnlyList<IReadOnlyList<string>>? rounds;
    private Action<AttemptRecord>? onAttempt;
    private ICodeBroker codeBroker = new RoslynCodeBroker();
    private IReadOnlyList<string> reservedToolNames = [];
    private Func<StandardAgent, StandardAgent>? compose;
    private Func<StandardAgent, StandardAgent>? composeImprover;
    private IEvaluationBroker? evaluationBroker;
    private IProposalBroker? proposalBroker;
    private IRequiredTestBroker requiredTestBroker = new NoRequiredTestBroker();
    private ISnapshotBroker? snapshotBroker;
    private IExperimentLogBroker? experimentLogBroker;
    private ILoggingBroker loggingBroker = new LoggingBroker(NullLogger<LoggingBroker>.Instance);
    private ITimeBroker timeBroker = new TimeBroker();
    private string? workFolder;

    /// <summary>The agent to improve, as V1: a folder holding <c>agent.json</c> and its files.</summary>
    public StandardImprovement Agent(string folder)
    {
        this.first = LoadVersion(folder);

        return this;
    }

    /// <summary>The agent to improve, as V1, already in memory.</summary>
    public StandardImprovement Agent(ImprovementVersion version)
    {
        this.first = version;

        return this;
    }

    /// <summary>The cases acceptance is decided on: a folder of case documents.</summary>
    public StandardImprovement DevelopmentCases(string folder) =>
        DevelopmentCases(LoadCases(folder));

    /// <summary>The cases acceptance is decided on.</summary>
    public StandardImprovement DevelopmentCases(IEnumerable<ImprovementCase> cases)
    {
        this.developmentCases = [.. cases];

        return this;
    }

    /// <summary>The cases the improver never sees, used once for the final comparison.</summary>
    public StandardImprovement ReservedCases(string folder) =>
        ReservedCases(LoadCases(folder));

    /// <summary>The cases the improver never sees, used once for the final comparison.</summary>
    public StandardImprovement ReservedCases(IEnumerable<ImprovementCase> cases)
    {
        this.reservedCases = [.. cases];

        return this;
    }

    /// <summary>
    /// Host code composed onto every agent the built-in evaluator runs (tools, delegates), the same
    /// way code composes beside a document (SPEC.md §4.8). Outside every version, so frozen.
    /// </summary>
    public StandardImprovement Compose(Func<StandardAgent, StandardAgent> compose)
    {
        this.compose = compose;

        return this;
    }

    /// <summary>Host code composed onto the built-in improver, which otherwise has no tools.</summary>
    public StandardImprovement ComposeImprover(Func<StandardAgent, StandardAgent> compose)
    {
        this.composeImprover = compose;

        return this;
    }

    /// <summary>The run's limits. Outside every version, so no candidate can change them.</summary>
    public StandardImprovement Limits(ImprovementLimits limits)
    {
        this.limits = limits;

        return this;
    }

    /// <summary>Narrow what a candidate may change. The list can only shrink.</summary>
    public StandardImprovement Mutable(params string[] entries)
    {
        this.mutableEntries = entries;

        return this;
    }

    // One round opens one set of entries, the next another (SPEC.md §4.17).
    internal StandardImprovement Rounds(IReadOnlyList<IReadOnlyList<string>> rounds)
    {
        this.rounds = rounds;

        return this;
    }

    internal StandardImprovement OnAttempt(Action<AttemptRecord> onAttempt)
    {
        this.onAttempt = onAttempt;

        return this;
    }

    // The tool names the host holds, which the agent's own code may not take.
    internal StandardImprovement ReservedToolNames(IReadOnlyList<string> names)
    {
        this.reservedToolNames = names;

        return this;
    }

    /// <summary>A custom compiler for the agent's own code.</summary>
    public StandardImprovement UseCompiler(ICodeBroker codeBroker)
    {
        this.codeBroker = codeBroker;

        return this;
    }

    /// <summary>
    /// Keep every version in <c>folder/versions/Vn</c> and the experiment log in
    /// <c>folder/RSI-LOG.md</c>. Without it both are kept in memory and returned in the report.
    /// </summary>
    public StandardImprovement WorkIn(string folder)
    {
        this.workFolder = Path.GetFullPath(folder);

        return this;
    }

    /// <summary>A custom evaluator broker in place of the built-in one.</summary>
    public StandardImprovement UseEvaluator(IEvaluationBroker evaluationBroker)
    {
        this.evaluationBroker = evaluationBroker;

        return this;
    }

    /// <summary>Evaluate a case with your own function: what the run did, before it is scored.</summary>
    public StandardImprovement OnEvaluate(
        Func<ImprovementVersion, ImprovementCase, CancellationToken, ValueTask<CaseObservation>> evaluate) =>
        UseEvaluator(new DelegateEvaluationBroker(evaluate));

    /// <summary>A custom improver broker in place of the version improving itself.</summary>
    public StandardImprovement UseImprover(IProposalBroker proposalBroker)
    {
        this.proposalBroker = proposalBroker;

        return this;
    }

    /// <summary>Propose with your own function. The rules for what it is given and returns hold.</summary>
    public StandardImprovement OnPropose(
        Func<ProposalRequest, CancellationToken, ValueTask<Proposal>> propose) =>
        UseImprover(new DelegateProposalBroker(propose));

    /// <summary>Required tests a candidate must pass before it is evaluated.</summary>
    public StandardImprovement UseRequiredTests(IRequiredTestBroker requiredTestBroker)
    {
        this.requiredTestBroker = requiredTestBroker;

        return this;
    }

    /// <summary>Required tests, as your own function: true when the candidate passes them.</summary>
    public StandardImprovement OnRequiredTests(
        Func<ImprovementVersion, CancellationToken, ValueTask<bool>> run) =>
        UseRequiredTests(new DelegateRequiredTestBroker(run));

    /// <summary>A custom store for versions.</summary>
    public StandardImprovement UseSnapshots(ISnapshotBroker snapshotBroker)
    {
        this.snapshotBroker = snapshotBroker;

        return this;
    }

    /// <summary>A custom sink for the experiment log.</summary>
    public StandardImprovement UseExperimentLog(IExperimentLogBroker experimentLogBroker)
    {
        this.experimentLogBroker = experimentLogBroker;

        return this;
    }

    /// <summary>A logging broker for the run's own errors.</summary>
    public StandardImprovement UseLogging(ILoggingBroker loggingBroker)
    {
        this.loggingBroker = loggingBroker;

        return this;
    }

    /// <summary>A clock, for a host that measures time its own way.</summary>
    public StandardImprovement UseTime(ITimeBroker timeBroker)
    {
        this.timeBroker = timeBroker;

        return this;
    }

    /// <summary>
    /// Run the improvement: the baseline, then attempts until a bound stops it, then the final
    /// comparison on the reserved cases. When working in a folder, the report is also written to
    /// <c>RSI-REPORT.md</c> beside the log.
    /// </summary>
    public async ValueTask<ImprovementReport> RunAsync(CancellationToken cancellationToken = default)
    {
        if (this.first is null)
        {
            throw new InvalidImprovementCoordinationException(
                message: "Name the agent to improve with Agent(folder) before running.");
        }

        ImprovementReport report = await Coordinate().ImproveAsync(
            new ImprovementRun(
                WithImprover(this.first),
                this.developmentCases,
                this.reservedCases,
                this.limits,
                this.mutableEntries,
                this.rounds,
                this.onAttempt),
            cancellationToken);

        if (this.workFolder is not null)
        {
            await File.WriteAllTextAsync(
                Path.Combine(this.workFolder, "RSI-REPORT.md"), Describe(report), cancellationToken);
        }

        return report;
    }

    /// <summary>
    /// The recursive test (SPEC.md §4.16): two improvers given the same parent, the same fresh
    /// failure and the same limits, in separate copies. Whether the second found a verified fix the
    /// first did not, or the same at less cost. Nothing is added to any history.
    /// </summary>
    public ValueTask<TrialReport> TrialAsync(
        ImprovementVersion parent,
        ImprovementVersion firstImprover,
        ImprovementVersion secondImprover,
        IEnumerable<ImprovementCase> cases,
        CancellationToken cancellationToken = default) =>
        Coordinate().TrialAsync(
            new TrialRequest(
                WithImprover(parent),
                WithImprover(firstImprover),
                WithImprover(secondImprover),
                [.. cases],
                this.limits,
                this.mutableEntries),
            cancellationToken);

    /// <summary>Reads a version folder: <c>agent.json</c> and every other file in it.</summary>
    public static ImprovementVersion LoadVersion(string folder)
    {
        string root = Path.GetFullPath(folder);
        string document = File.ReadAllText(Path.Combine(root, "agent.json"));
        var files = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            string path = Path.GetRelativePath(root, file).Replace('\\', '/');

            if (path is "agent.json" or "version.json")
            {
                continue;
            }

            files[path] = File.ReadAllText(file);
        }

        return new ImprovementVersion("V1", Parent: null, document, files);
    }

    /// <summary>
    /// Composes the agent a version folder holds, such as <c>rsi-run/versions/V2</c>: every path
    /// its document names among the version's files is read from that folder, whatever the
    /// current directory. Adopting a version is the host's act; nothing is deployed for it.
    /// Keep chaining host code (the brain's key, tools) after it.
    /// </summary>
    public static StandardAgent Adopt(string folder)
    {
        string root = Path.GetFullPath(folder);

        return StandardAgent.FromJson(MaterializedVersion.ResolveIn(LoadVersion(root), root));
    }

    /// <summary>Reads every case document in a folder: one case, or an array of them, per file.</summary>
    public static IReadOnlyList<ImprovementCase> LoadCases(string folder)
    {
        List<ImprovementCase> cases = [];

        foreach (string file in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
        {
            string json = File.ReadAllText(file);

            if (json.TrimStart().StartsWith('['))
            {
                cases.AddRange(JsonSerializer.Deserialize<List<ImprovementCase>>(json, caseOptions)!);
            }
            else
            {
                cases.Add(JsonSerializer.Deserialize<ImprovementCase>(json, caseOptions)!);
            }
        }

        return cases;
    }

    /// <summary>The report as Markdown: versions, final comparison, time between versions, why it stopped.</summary>
    public static string Describe(ImprovementReport report)
    {
        var text = new StringBuilder();
        text.AppendLine("# Self-improvement report").AppendLine();
        text.AppendLine($"Stopped: {report.StopReason}{(report.Blocker is null ? "" : $" ({report.Blocker})")}.");
        text.AppendLine($"Attempts: {report.Log.Count}. Accepted versions: {string.Join(" -> ", report.Versions.Select(version => version.Name))}.");
        text.AppendLine($"Recommended: {report.Recommended.Name} ({Short(report.Recommended.Identity)}).").AppendLine();

        if (report.TimeBetweenVersions.Count > 0)
        {
            text.AppendLine("## Time between accepted versions").AppendLine();

            for (int index = 0; index < report.TimeBetweenVersions.Count; index++)
            {
                text.AppendLine(
                    $"- {report.Versions[index].Name} -> {report.Versions[index + 1].Name}: "
                        + $"{report.TimeBetweenVersions[index].TotalMinutes.ToString("0.0", CultureInfo.InvariantCulture)} minutes");
            }

            text.AppendLine();
        }

        text.AppendLine("## Final comparison on the reserved cases").AppendLine();

        if (report.FinalComparison is null)
        {
            text.AppendLine(report.Versions.Count < 2
                ? "No version was accepted, so there is nothing to compare; V1 stands."
                : "Not run: no reserved cases, or the run was cancelled. The gain is unconfirmed.");
        }
        else
        {
            FinalComparison comparison = report.FinalComparison;
            text.AppendLine($"- {comparison.First.Version} held {comparison.First.HeldCases.Count} reserved cases.");
            text.AppendLine($"- {comparison.Last.Version} held {comparison.Last.HeldCases.Count} reserved cases.");
            text.AppendLine($"- Regressions: {(comparison.Regressions.Count == 0 ? "none" : string.Join(", ", comparison.Regressions))}.");
            text.AppendLine(comparison.Confirmed
                ? $"- Confirmed. {comparison.Last.Version} is the recommended version."
                : $"- Unconfirmed. {comparison.Fallback} remains the fallback.");
        }

        text.AppendLine().AppendLine("## Experiment log").AppendLine();
        text.AppendLine(ExperimentLogService.Header);

        foreach (var record in report.Log)
        {
            text.AppendLine(ExperimentLogService.Row(record));
        }

        return text.ToString();
    }

    private static string Short(string identity) =>
        identity.Length >= 12 ? identity[..12] : identity;

    // A version with no improver files is given the default improver skill, so V1 carries the
    // strategy it improves by and every later version can change it. One that carries its own code,
    // its data or a choice of brains is given the skill that says how to rewrite those.
    private static ImprovementVersion WithImprover(ImprovementVersion version)
    {
        if (version.Files.Keys.Any(path => path.StartsWith(AgentProposalBroker.ImproverFolder + "/", StringComparison.Ordinal)))
        {
            return version;
        }

        bool threeNatures = System.Text.Json.Nodes.JsonNode.Parse(version.Document) is System.Text.Json.Nodes.JsonObject document
            && (document.ContainsKey(SelfVersion.CodeEntry)
                || document.ContainsKey(SelfVersion.DataEntry)
                || document.ContainsKey(SelfVersion.ModelsEntry));

        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(
            $"Standard.Agents.Improvements.Prompts.{(threeNatures ? "improve-natures" : "improve")}.md")!;

        using var reader = new StreamReader(stream);

        var files = new SortedDictionary<string, string>(
            version.Files.ToDictionary(pair => pair.Key, pair => pair.Value), StringComparer.Ordinal)
        {
            [ImproverSkill] = reader.ReadToEnd()
        };

        return version with { Files = files };
    }

    private ImprovementCoordinationService Coordinate()
    {
        ISnapshotBroker snapshots = this.snapshotBroker
            ?? (this.workFolder is null ? new InMemorySnapshotBroker() : new FileSnapshotBroker(this.workFolder));

        IExperimentLogBroker log = this.experimentLogBroker
            ?? (this.workFolder is null
                ? new InMemoryExperimentLogBroker()
                : new MarkdownExperimentLogBroker(Path.Combine(this.workFolder, "RSI-LOG.md")));

        var snapshotService = new SnapshotService(snapshots, this.loggingBroker);

        return new ImprovementCoordinationService(
            new CandidateOrchestrationService(
                new ProposalService(
                    this.proposalBroker ?? new AgentProposalBroker(this.composeImprover),
                    this.loggingBroker),
                snapshotService,
                new CodeService(this.codeBroker, this.loggingBroker, this.reservedToolNames),
                this.loggingBroker),
            new AssessmentOrchestrationService(
                new RequiredTestService(this.requiredTestBroker, this.loggingBroker),
                new EvaluationService(
                    this.evaluationBroker ?? new AgentEvaluationBroker(this.compose),
                    this.loggingBroker),
                new AcceptanceService(this.loggingBroker),
                this.loggingBroker),
            new HistoryOrchestrationService(
                new ExperimentLogService(log, this.loggingBroker),
                snapshotService,
                this.loggingBroker),
            this.timeBroker,
            this.loggingBroker);
    }
}
