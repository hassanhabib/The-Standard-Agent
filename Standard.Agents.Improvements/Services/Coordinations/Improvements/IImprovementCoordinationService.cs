// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Improvements;

namespace Standard.Agents.Improvements.Services.Coordinations.Improvements;

public interface IImprovementCoordinationService
{
    ValueTask<ImprovementReport> ImproveAsync(ImprovementRun run, CancellationToken cancellationToken);

    ValueTask<TrialReport> TrialAsync(TrialRequest request, CancellationToken cancellationToken);
}
