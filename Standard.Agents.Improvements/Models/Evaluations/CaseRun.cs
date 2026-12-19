// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Evaluations;

/// <summary>One run of one case, scored.</summary>
public sealed record CaseRun(
    string CaseName,
    bool Passed,
    CaseObservation Observation);
