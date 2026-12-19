// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Evaluations;

namespace Standard.Agents.Improvements.Models.Improvements;

/// <summary>
/// V1 and the last accepted version on the reserved cases, under identical conditions (SPEC.md
/// §4.16). Unconfirmed when the last version holds no more reserved cases than V1 or loses one
/// V1 held; V1 is then the fallback.
/// </summary>
public sealed record FinalComparison(
    Evaluation First,
    Evaluation Last,
    IReadOnlyList<string> Regressions,
    bool Confirmed,
    string Fallback);
