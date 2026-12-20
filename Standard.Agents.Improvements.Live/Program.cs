// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

// A live self-improvement run (SPEC.md §4.16). The travel-desk agent in demo/agent is V1. It
// runs the development cases twice on LLooMA, reads its own failures, proposes one change to
// itself, and the fixed evaluator keeps the change only when the acceptance rule says it got
// better. The reserved cases are never shown to it; they decide at the end whether the gain is
// confirmed. The key is composed in by the host, so it never enters a version, a log or a report.

using System.Globalization;
using Standard.Agents;
using Standard.Agents.Improvements;
using Standard.Agents.Improvements.Models.Improvements;

const string KeyFileFlag = "--key-file";
const string WorkFlag = "--work";
const string AttemptsFlag = "--attempts";
const string VersionFlag = "--max-version";

string apiUrl = Environment.GetEnvironmentVariable("PEERLLM_API_URL") ?? "https://api.peerllm.com/v1/";
string model = Environment.GetEnvironmentVariable("PEERLLM_MODEL") ?? "LLooMA2.0";
string? apiKey = Environment.GetEnvironmentVariable("PEERLLM_API_KEY");
string demo = Path.Combine(AppContext.BaseDirectory, "demo");
string work = Path.Combine(Directory.GetCurrentDirectory(), "rsi-run");
var limits = new ImprovementLimits();

for (int index = 0; index < args.Length; index++)
{
    switch (args[index])
    {
        case KeyFileFlag:
            apiKey = (await File.ReadAllTextAsync(args[++index])).Trim();

            break;

        case WorkFlag:
            work = Path.GetFullPath(args[++index]);

            break;

        case AttemptsFlag:
            limits = limits with { MaxAttempts = int.Parse(args[++index], CultureInfo.InvariantCulture) };

            break;

        case VersionFlag:
            limits = limits with { MaxVersion = int.Parse(args[++index], CultureInfo.InvariantCulture) };

            break;

        default:
            demo = Path.GetFullPath(args[index]);

            break;
    }
}

if (string.IsNullOrWhiteSpace(apiKey))
{
    Console.WriteLine($"No PeerLLM key. Set PEERLLM_API_KEY, or pass {KeyFileFlag} <path>. Exit 3.");

    return 3;
}

if (Directory.Exists(work) && Directory.EnumerateFileSystemEntries(work).Any())
{
    Console.WriteLine($"{work} is not empty. A run starts from a fresh folder; pass {WorkFlag} <folder>. Exit 2.");

    return 2;
}

Directory.CreateDirectory(work);
string logPath = Path.Combine(work, "RSI-LOG.md");

Console.WriteLine($"Model: {model} at {apiUrl}");
Console.WriteLine($"Agent: {Path.Combine(demo, "agent")}");
Console.WriteLine($"Work:  {work}");
Console.WriteLine();

StandardAgent WithBrain(StandardAgent agent) =>
    agent.Brain(apiUrl, apiKey, model, temperature: 0, maxTokens: 2048, timeoutSeconds: 180);

using var watching = new CancellationTokenSource();
Task watcher = WatchAsync(logPath, watching.Token);

ImprovementReport report = await new StandardImprovement()
    .Agent(Path.Combine(demo, "agent"))
    .DevelopmentCases(Path.Combine(demo, "cases", "development"))
    .ReservedCases(Path.Combine(demo, "cases", "reserved"))
    .Compose(WithBrain)
    .ComposeImprover(WithBrain)
    .Limits(limits)
    .WorkIn(work)
    .RunAsync();

watching.Cancel();
await watcher;

Console.WriteLine();
Console.WriteLine(StandardImprovement.Describe(report));
Console.WriteLine($"Log:    {logPath}");
Console.WriteLine($"Report: {Path.Combine(work, "RSI-REPORT.md")}");

return report.Versions.Count > 1 ? 0 : 1;

// Prints each row of RSI-LOG.md as it is written, so a run can be watched while it works.
static async Task WatchAsync(string path, CancellationToken cancellationToken)
{
    int printed = 0;

    while (true)
    {
        if (File.Exists(path))
        {
            string[] lines = await File.ReadAllLinesAsync(path, CancellationToken.None);

            foreach (string line in lines.Skip(printed))
            {
                Console.WriteLine(line);
            }

            printed = lines.Length;
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
