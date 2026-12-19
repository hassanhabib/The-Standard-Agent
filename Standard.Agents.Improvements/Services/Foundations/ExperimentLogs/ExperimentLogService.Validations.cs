// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Exceptions;

namespace Standard.Agents.Improvements.Services.Foundations.ExperimentLogs;

public partial class ExperimentLogService
{
    private static void ValidateRecord(AttemptRecord record)
    {
        if (record is null)
        {
            throw new InvalidExperimentLogException(message: "The attempt to record is required.");
        }

        if (record.Number < 1)
        {
            throw new InvalidExperimentLogException(message: "Attempts are numbered from 1.");
        }

        if (string.IsNullOrWhiteSpace(record.Parent))
        {
            throw new InvalidExperimentLogException(message: "An attempt names the version it started from.");
        }

        if (string.IsNullOrWhiteSpace(record.Evidence))
        {
            throw new InvalidExperimentLogException(message: "An attempt records the evidence for its decision.");
        }
    }
}
