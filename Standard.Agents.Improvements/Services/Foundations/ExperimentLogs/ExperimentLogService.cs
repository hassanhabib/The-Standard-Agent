// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Globalization;
using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Brokers.ExperimentLogs;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Evaluations;

namespace Standard.Agents.Improvements.Services.Foundations.ExperimentLogs;

// The experiment log (SPEC.md §4.16): one row per attempt, appended, refused, rejected and
// inconclusive attempts included, because a log of only the wins says nothing about how they were
// found.
public partial class ExperimentLogService : IExperimentLogService
{
    public const string Header =
        "| Attempt | Parent | Change and prediction | Cases passed | Time | Tokens | Tool calls | Decision and evidence |\n"
            + "| --- | --- | --- | --- | --- | --- | --- | --- |";

    private readonly IExperimentLogBroker experimentLogBroker;
    private readonly ILoggingBroker loggingBroker;

    public ExperimentLogService(IExperimentLogBroker experimentLogBroker, ILoggingBroker loggingBroker)
    {
        this.experimentLogBroker = experimentLogBroker;
        this.loggingBroker = loggingBroker;
    }

    public ValueTask<AttemptRecord> AddAttemptAsync(AttemptRecord record) =>
        TryCatch(async () =>
        {
            ValidateRecord(record);
            await this.experimentLogBroker.AppendLineAsync(Header, Row(record));

            return record;
        });

    public static string Row(AttemptRecord record)
    {
        Evaluation? evaluation = record.Evaluation;

        string[] cells =
        [
            record.Number.ToString(CultureInfo.InvariantCulture),
            record.Parent,
            $"{record.Change} Prediction: {record.Prediction}",
            PerRun(evaluation, run => $"{run.PassedCount}/{run.Cases.Count}"),
            PerRun(evaluation, run => run.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + "s"),
            PerRun(evaluation, run => run.Tokens.ToString("N0", CultureInfo.InvariantCulture)),
            PerRun(evaluation, run => run.ToolCalls.ToString(CultureInfo.InvariantCulture)),
            record.Accepted is null
                ? $"{record.Decision}: {record.Evidence}"
                : $"{record.Decision} as {record.Accepted}: {record.Evidence}"
        ];

        return "| " + string.Join(" | ", cells.Select(Cell)) + " |";
    }

    private static string PerRun(Evaluation? evaluation, Func<EvaluationRun, string> format) =>
        evaluation is null || evaluation.Runs.Count == 0
            ? "-"
            : string.Join(", ", evaluation.Runs.Select(format));

    private static string Cell(string text) =>
        text.Replace("|", "\\|", StringComparison.Ordinal)
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal);
}
