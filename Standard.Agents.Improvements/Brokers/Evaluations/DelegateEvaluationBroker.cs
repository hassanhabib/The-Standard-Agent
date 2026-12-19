// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Cases;
using Standard.Agents.Improvements.Models.Evaluations;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Brokers.Evaluations;

public sealed class DelegateEvaluationBroker : IEvaluationBroker
{
    private readonly Func<ImprovementVersion, ImprovementCase, CancellationToken, ValueTask<CaseObservation>> run;

    public DelegateEvaluationBroker(
        Func<ImprovementVersion, ImprovementCase, CancellationToken, ValueTask<CaseObservation>> run) =>
        this.run = run;

    public ValueTask<CaseObservation> RunCaseAsync(
        ImprovementVersion version,
        ImprovementCase improvementCase,
        CancellationToken cancellationToken) =>
        this.run(version, improvementCase, cancellationToken);
}
