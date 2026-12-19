// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Attempts;

/// <summary>What the acceptance rule decided, and the clause that decided it.</summary>
public sealed record AcceptanceVerdict(
    bool Accepted,
    AcceptanceClause Clause,
    string Evidence);
