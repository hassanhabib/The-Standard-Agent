// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Attempts;
using Standard.Agents.Improvements.Models.Evaluations;

namespace Standard.Agents.Improvements.Services.Foundations.Acceptances;

public interface IAcceptanceService
{
    ValueTask<AcceptanceVerdict> DecideAsync(
        Evaluation parent,
        Evaluation candidate,
        bool requiredTestsPassed,
        double efficiencyThreshold);
}
