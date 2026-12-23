// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Attempts;

namespace Standard.Agents.Improvements.Services.Foundations.ExperimentLogs;

public interface IExperimentLogService
{
    ValueTask<AttemptRecord> AddAttemptAsync(AttemptRecord record);
}
