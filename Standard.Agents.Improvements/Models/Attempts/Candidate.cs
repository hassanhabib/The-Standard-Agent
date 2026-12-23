// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Models.Attempts;

/// <summary>
/// A proposal and the version derived from it, not yet evaluated; or the proposal and why
/// derivation refused it, so a refused attempt is still logged with what it proposed.
/// </summary>
public sealed record Candidate(Proposal Proposal, ImprovementVersion? Version, string? Refusal = null);
