// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Models.Clients.Agents;

/// <summary>
/// What the loop decided, at the moment it decided it (SPEC.md §4.14.2): carried on a
/// <see cref="AgentStreamEventType.Status"/> event beside the prose, for a consumer that is not a
/// person. Observability only: it is never part of the answer, never enters the observations or
/// the session, and never carries a value redaction withheld from the Brain.
/// </summary>
/// <param name="Kind">Which decision this is.</param>
/// <param name="Subjects">
/// What it concerns: the kinds of source recalled, the tools offered, the tool acted on, the
/// labels redacted. Empty when the kind names its own subject.
/// </param>
/// <param name="CallId">The model-minted call id, on the tool kinds and on approval.</param>
/// <param name="Reason">
/// On <see cref="AgentSignalKind.ToolDenied"/>: <c>perimeter</c>, <c>policy</c>,
/// <c>selection</c> or <c>unknown</c>.
/// </param>
public sealed record AgentSignal(
    AgentSignalKind Kind,
    IReadOnlyList<string> Subjects,
    string? CallId = null,
    string? Reason = null);
