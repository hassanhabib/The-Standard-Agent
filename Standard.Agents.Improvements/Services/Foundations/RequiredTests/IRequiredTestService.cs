// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Foundations.RequiredTests;

public interface IRequiredTestService
{
    ValueTask<bool> RunRequiredTestsAsync(ImprovementVersion version, CancellationToken cancellationToken);
}
