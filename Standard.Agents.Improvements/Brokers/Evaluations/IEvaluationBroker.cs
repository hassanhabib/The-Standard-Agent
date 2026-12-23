// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Evaluations;

public interface IEvaluationBroker
{
    ValueTask<CaseObservation> RunCaseAsync(
        ImprovementVersion version,
        ImprovementCase improvementCase,
        CancellationToken cancellationToken);
}
