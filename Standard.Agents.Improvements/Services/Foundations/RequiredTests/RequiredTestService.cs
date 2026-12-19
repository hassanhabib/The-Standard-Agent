// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Brokers.RequiredTests;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Foundations.RequiredTests;

// The host's required tests (SPEC.md §4.16). A candidate that fails them is rejected whatever its
// score; a suite that cannot be run is a dependency failure, never a pass.
public partial class RequiredTestService : IRequiredTestService
{
    private readonly IRequiredTestBroker requiredTestBroker;
    private readonly ILoggingBroker loggingBroker;

    public RequiredTestService(IRequiredTestBroker requiredTestBroker, ILoggingBroker loggingBroker)
    {
        this.requiredTestBroker = requiredTestBroker;
        this.loggingBroker = loggingBroker;
    }

    public ValueTask<bool> RunRequiredTestsAsync(
        ImprovementVersion version,
        CancellationToken cancellationToken) =>
        TryCatch(async () =>
        {
            if (version is null)
            {
                throw new InvalidRequiredTestException(message: "The version to test is required.");
            }

            return await this.requiredTestBroker.RunRequiredTestsAsync(version, cancellationToken);
        });
}
