// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.RequiredTests;

public sealed class DelegateRequiredTestBroker : IRequiredTestBroker
{
    private readonly Func<ImprovementVersion, CancellationToken, ValueTask<bool>> run;

    public DelegateRequiredTestBroker(Func<ImprovementVersion, CancellationToken, ValueTask<bool>> run) =>
        this.run = run;

    public ValueTask<bool> RunRequiredTestsAsync(ImprovementVersion version, CancellationToken cancellationToken) =>
        this.run(version, cancellationToken);
}
