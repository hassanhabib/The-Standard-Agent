// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Orchestrations.Histories;

public interface IHistoryOrchestrationService
{
    ValueTask<ImprovementVersion> ActivateVersionAsync(ImprovementVersion version);

    ValueTask<AttemptRecord> RecordAttemptAsync(AttemptRecord record);
}
