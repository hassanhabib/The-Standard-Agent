// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Improvements;

public enum ImprovementStopReason
{
    // The maximum version was accepted.
    MaxVersionReached,

    // The maximum number of attempts ran.
    MaxAttemptsReached,

    // Too many attempts in a row were not accepted.
    ConsecutiveWithoutAcceptance,

    // The caller cancelled the run.
    Cancelled,

    // The baseline could not be composed or evaluated; nothing was attempted.
    Blocked
}
