// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Brokers.ExperimentLogs;

public interface IExperimentLogBroker
{
    // Appends one line; a log that does not exist yet is started with the header first.
    ValueTask AppendLineAsync(string header, string line);
}
