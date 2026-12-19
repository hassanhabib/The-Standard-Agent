// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Brokers.ExperimentLogs;

// RSI-LOG.md: one Markdown table row per attempt, appended, never rewritten (SPEC.md §4.16).
public sealed class MarkdownExperimentLogBroker : IExperimentLogBroker
{
    private readonly string path;
    private readonly SemaphoreSlim gate = new(1, 1);

    public MarkdownExperimentLogBroker(string path) =>
        this.path = Path.GetFullPath(path);

    public async ValueTask AppendLineAsync(string header, string line)
    {
        await this.gate.WaitAsync();

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(this.path)!);

            if (File.Exists(this.path) is false)
            {
                await File.WriteAllTextAsync(this.path, header + Environment.NewLine);
            }

            await File.AppendAllTextAsync(this.path, line + Environment.NewLine);
        }
        finally
        {
            this.gate.Release();
        }
    }
}
