// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Snapshots;

public interface ISnapshotBroker
{
    ValueTask WriteVersionAsync(ImprovementVersion version);

    ValueTask<ImprovementVersion?> ReadVersionAsync(string name);
}
