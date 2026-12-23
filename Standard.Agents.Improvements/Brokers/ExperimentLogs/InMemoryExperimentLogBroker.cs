// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Brokers.ExperimentLogs;

public sealed class InMemoryExperimentLogBroker : IExperimentLogBroker
{
    private readonly List<string> lines = [];
    private readonly object gate = new();

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (this.gate)
            {
                return [.. this.lines];
            }
        }
    }

    public ValueTask AppendLineAsync(string header, string line)
    {
        lock (this.gate)
        {
            if (this.lines.Count == 0)
            {
                this.lines.Add(header);
            }

            this.lines.Add(line);
        }

        return ValueTask.CompletedTask;
    }
}
