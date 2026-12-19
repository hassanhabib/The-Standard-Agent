// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Foundations.Snapshots;

public interface ISnapshotService
{
    ValueTask<ImprovementVersion> SaveVersionAsync(ImprovementVersion version);

    ValueTask<ImprovementVersion> RetrieveVersionAsync(string name);

    ValueTask<ImprovementVersion> DeriveVersionAsync(
        ImprovementVersion parent,
        ProposalChange change,
        string name,
        IReadOnlyList<string> mutableEntries);
}
