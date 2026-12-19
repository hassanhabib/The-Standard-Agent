// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Evaluations;

namespace Standard.Agents.Improvements.Models.Attempts;

/// <summary>A candidate tested, evaluated and decided. No evaluation when a required test failed.</summary>
public sealed record Assessment(Evaluation? Evaluation, AcceptanceVerdict Verdict);
