// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.RequiredTests;

public interface IRequiredTestBroker
{
    ValueTask<bool> RunRequiredTestsAsync(ImprovementVersion version, CancellationToken cancellationToken);
}
