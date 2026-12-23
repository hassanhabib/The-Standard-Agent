// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.RequiredTests;

// No required tests were configured: there is nothing to fail.
public sealed class NoRequiredTestBroker : IRequiredTestBroker
{
    public ValueTask<bool> RunRequiredTestsAsync(ImprovementVersion version, CancellationToken cancellationToken) =>
        ValueTask.FromResult(true);
}
