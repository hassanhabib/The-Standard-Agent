// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Collections.Concurrent;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Snapshots;

public sealed class InMemorySnapshotBroker : ISnapshotBroker
{
    private readonly ConcurrentDictionary<string, ImprovementVersion> versions = new();

    public ValueTask WriteVersionAsync(ImprovementVersion version)
    {
        this.versions[version.Name] = version;

        return ValueTask.CompletedTask;
    }

    public ValueTask<ImprovementVersion?> ReadVersionAsync(string name) =>
        ValueTask.FromResult(this.versions.GetValueOrDefault(name));
}
