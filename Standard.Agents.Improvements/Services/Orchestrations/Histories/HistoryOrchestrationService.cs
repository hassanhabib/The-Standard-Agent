// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Foundations.ExperimentLogs;
using Standard.Agents.Improvements.Services.Foundations.Snapshots;

namespace Standard.Agents.Improvements.Services.Orchestrations.Histories;

// What the run keeps: the versions it accepted and the record of every attempt (SPEC.md §4.16).
// A version is activated by saving it and loading it back, and the next improver is composed only
// from a version whose loaded identity is the identity that was accepted.
public partial class HistoryOrchestrationService : IHistoryOrchestrationService
{
    private readonly IExperimentLogService experimentLogService;
    private readonly ISnapshotService snapshotService;
    private readonly ILoggingBroker loggingBroker;

    public HistoryOrchestrationService(
        IExperimentLogService experimentLogService,
        ISnapshotService snapshotService,
        ILoggingBroker loggingBroker)
    {
        this.experimentLogService = experimentLogService;
        this.snapshotService = snapshotService;
        this.loggingBroker = loggingBroker;
    }

    public ValueTask<ImprovementVersion> ActivateVersionAsync(ImprovementVersion version) =>
        TryCatch(async () =>
        {
            ImprovementVersion saved = await this.snapshotService.SaveVersionAsync(version);
            ImprovementVersion loaded = await this.snapshotService.RetrieveVersionAsync(saved.Name);

            if (loaded.Identity != saved.Identity)
            {
                throw new InvalidHistoryOrchestrationException(
                    message: $"The version loaded as '{saved.Name}' is not the version that was accepted.");
            }

            return loaded;
        });

    public ValueTask<AttemptRecord> RecordAttemptAsync(AttemptRecord record) =>
        TryCatch(async () => await this.experimentLogService.AddAttemptAsync(record));
}
