// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Globalization;
using System.Text;
using Standard.Agents.Improvements;
using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Improvements;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents;

/// <summary>
/// What an agent's self-improvement did: whether it kept what it learned, what changed each
/// round, and how it answered before and after.
/// </summary>
public sealed class Improvement
{
    private readonly IReadOnlyList<string> ownFolders;
    private readonly SelfSource source;

    internal Improvement(
        ImprovementReport report,
        bool improved,
        IReadOnlyList<string> ownFolders,
        SelfSource? source = null)
    {
        this.source = source ?? new SelfSource(null, null, []);
        this.Report = report;
        this.Improved = improved;
        this.ownFolders = ownFolders;
        this.Answers = BuildAnswers(report, improved);
        this.Summary = BuildSummary(report, improved, this.Answers);
    }

    /// <summary>
    /// True when the agent did better on the exam than before, with nothing it used to pass lost,
    /// and so switched to its improved skills.
    /// </summary>
    public bool Improved { get; }

    /// <summary>The version the agent runs now: V1 when it kept nothing.</summary>
    public string Version => this.Improved ? this.Report.Versions[^1].Name : this.Report.Versions[0].Name;

    /// <summary>
    /// The brain that version runs, when the agent was offered a choice of one. Saving writes
    /// files; a host that wants the next start on this brain names it in <c>.Brain(...)</c>.
    /// </summary>
    public string? Model => SelfVersion.Model(this.Improved ? this.Report.Versions[^1] : this.Report.Versions[0]);

    /// <summary>Every case, with the answer before and, when it improved, the answer after.</summary>
    public IReadOnlyList<ImprovementAnswer> Answers { get; }

    /// <summary>A plain-language account of the improvement.</summary>
    public string Summary { get; }

    /// <summary>The whole record: every version, every round's evidence, the exam.</summary>
    public ImprovementReport Report { get; }

    /// <summary>The experiment log, one row per round (RSI-LOG.md's table).</summary>
    public string Log => StandardImprovement.Describe(this.Report);

    /// <summary>
    /// Writes the improved agent over the folders it was given: its skills, and its own code and
    /// data when it has them. Nothing is written when it did not improve.
    /// </summary>
    /// <returns>True when files were written.</returns>
    public async ValueTask<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        bool saved = await WriteAsync(this.ownFolders, cancellationToken);

        if (saved)
        {
            await WriteOwnAsync(this.source.CodeFolder, SelfVersion.CodeEntry, SelfVersion.Code, "*.cs", cancellationToken);
            await WriteOwnAsync(this.source.DataFolder, SelfVersion.DataEntry, SelfVersion.Data, "*", cancellationToken);
        }

        return saved;
    }

    /// <summary>
    /// Writes the improved skills to another folder, such as the project's own skills folder
    /// rather than the copy in the build output. Nothing is written when it did not improve.
    /// </summary>
    /// <returns>True when skills were written.</returns>
    public ValueTask<bool> SaveAsync(string folder, CancellationToken cancellationToken = default) =>
        WriteAsync(
            this.ownFolders.Count == 1
                ? [Path.GetFullPath(folder)]
                : [.. Enumerable.Range(1, this.ownFolders.Count)
                    .Select(number => Path.Combine(Path.GetFullPath(folder), number.ToString(CultureInfo.InvariantCulture)))],
            cancellationToken);

    private async ValueTask WriteOwnAsync(
        string? folder,
        string entry,
        Func<ImprovementVersion, IReadOnlyDictionary<string, string>> read,
        string pattern,
        CancellationToken cancellationToken)
    {
        if (folder is null)
        {
            return;
        }

        Dictionary<string, string> kept = read(this.Report.Versions[^1]).ToDictionary(
            file => file.Key.StartsWith(entry + "/", StringComparison.Ordinal) ? file.Key[(entry.Length + 1)..] : file.Key,
            file => file.Value);

        Directory.CreateDirectory(folder);

        foreach (string stale in Directory.GetFiles(folder, pattern, SearchOption.AllDirectories))
        {
            if (kept.ContainsKey(Path.GetRelativePath(folder, stale).Replace('\\', '/')) is false)
            {
                File.Delete(stale);
            }
        }

        foreach ((string path, string content) in kept)
        {
            string target = Path.Combine(folder, path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await File.WriteAllTextAsync(target, content, cancellationToken);
        }
    }

    private async ValueTask<bool> WriteAsync(IReadOnlyList<string> targets, CancellationToken cancellationToken)
    {
        if (this.Improved is false)
        {
            return false;
        }

        ImprovementVersion last = this.Report.Versions[^1];
        string staging = Path.Combine(Path.GetTempPath(), "standard-agents-improvement", Guid.NewGuid().ToString("N"));

        try
        {
            IReadOnlyList<string> sources = SelfVersion.Write(last, staging);

            for (int index = 0; index < targets.Count && index < sources.Count; index++)
            {
                Directory.CreateDirectory(targets[index]);
                string[] kept = Directory.Exists(sources[index])
                    ? Directory.GetFiles(sources[index], "*.md", SearchOption.AllDirectories)
                    : [];

                foreach (string stale in Directory.GetFiles(targets[index], "*.md", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(targets[index], stale);

                    if (File.Exists(Path.Combine(sources[index], relative)) is false)
                    {
                        File.Delete(stale);
                    }
                }

                foreach (string source in kept)
                {
                    string target = Path.Combine(targets[index], Path.GetRelativePath(sources[index], source));
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);

                    await File.WriteAllTextAsync(
                        target, await File.ReadAllTextAsync(source, cancellationToken), cancellationToken);
                }
            }

            return true;
        }
        finally
        {
            try
            {
                Directory.Delete(staging, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    private static IReadOnlyList<ImprovementAnswer> BuildAnswers(ImprovementReport report, bool improved)
    {
        Evaluation? practiceAfter = improved
            ? report.Log.LastOrDefault(record => record.Accepted == report.Versions[^1].Name)?.Evaluation
            : null;

        return
        [
            .. Pair(report.Baseline, practiceAfter, exam: false),
            .. Pair(report.FinalComparison?.First, improved ? report.FinalComparison?.Last : null, exam: true)
        ];
    }

    private static IEnumerable<ImprovementAnswer> Pair(Evaluation? before, Evaluation? after, bool exam)
    {
        if (before is null || before.Runs.Count == 0)
        {
            yield break;
        }

        foreach (CaseRun run in before.Runs[0].Cases)
        {
            CaseRun? later = after?.Runs.Count > 0
                ? after.Runs[0].Cases.FirstOrDefault(caseRun => caseRun.CaseName == run.CaseName)
                : null;

            yield return new ImprovementAnswer(
                run.CaseName,
                exam,
                run.Observation.Answer,
                run.Passed,
                later?.Observation.Answer,
                later?.Passed);
        }
    }

    private static string BuildSummary(
        ImprovementReport report,
        bool improved,
        IReadOnlyList<ImprovementAnswer> answers)
    {
        var text = new StringBuilder();
        FinalComparison? exam = report.FinalComparison;

        text.AppendLine(improved
            ? $"Improved: {report.Versions[0].Name} -> {report.Versions[^1].Name}. It passed the exam, so the agent now runs {report.Versions[^1].Name}."
            : report.Versions.Count > 1
                ? $"Not kept: it reached {report.Versions[^1].Name} on practice, but did not do better on the exam, so the agent stays {report.Versions[0].Name}."
                : $"Not improved: no change it tried did better on practice, so the agent stays {report.Versions[0].Name}.");

        if (report.Blocker is not null)
        {
            text.AppendLine($"Stopped: {report.Blocker}");
        }

        if (exam is not null)
        {
            int total = answers.Count(answer => answer.Exam);
            text.AppendLine($"Exam: {exam.First.HeldCases.Count} of {total} before, {exam.Last.HeldCases.Count} of {total} after.");
        }

        text.AppendLine().AppendLine("Rounds:");

        foreach (AttemptRecord record in report.Log)
        {
            string outcome = record.Decision == AttemptDecision.Accepted
                ? $"kept as {record.Accepted}"
                : $"{record.Decision.ToString().ToLowerInvariant()}: {record.Evidence}";

            text.AppendLine($"{record.Number}. {record.Parent}: {(string.IsNullOrWhiteSpace(record.Change) ? "(no change proposed)" : record.Change)}");

            if (record.Evaluation is { Runs.Count: > 0 } evaluation)
            {
                text.AppendLine($"   Practice: {string.Join(", ", evaluation.Runs.Select(run => $"{run.PassedCount}/{run.Cases.Count}"))}");
            }

            text.AppendLine($"   {outcome}");
        }

        text.AppendLine().AppendLine("Before and after:");

        foreach (ImprovementAnswer answer in answers)
        {
            text.AppendLine($"- {answer.Case}{(answer.Exam ? " (exam)" : "")}");
            text.AppendLine($"  before {(answer.PassedBefore ? "pass" : "fail")}: {OneLine(answer.Before)}");

            if (answer.After is not null)
            {
                text.AppendLine($"  after  {(answer.PassedAfter is true ? "pass" : "fail")}: {OneLine(answer.After)}");
            }
        }

        return text.ToString();
    }

    private static string OneLine(string answer)
    {
        string flat = answer.ReplaceLineEndings(" ").Trim();

        return flat.Length <= 160 ? flat : flat[..157] + "...";
    }
}

/// <summary>One case's answer before the improvement and after it.</summary>
/// <param name="Case">The case's name.</param>
/// <param name="Exam">True for an exam case, which the agent never saw while it learned.</param>
/// <param name="Before">The answer the agent gave before it improved.</param>
/// <param name="PassedBefore">Whether that answer passed.</param>
/// <param name="After">The improved agent's answer; null when it kept nothing.</param>
/// <param name="PassedAfter">Whether that answer passed; null when it kept nothing.</param>
public sealed record ImprovementAnswer(
    string Case,
    bool Exam,
    string Before,
    bool PassedBefore,
    string? After,
    bool? PassedAfter);
