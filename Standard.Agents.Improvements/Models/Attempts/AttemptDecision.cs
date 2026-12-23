// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Attempts;

public enum AttemptDecision
{
    // The acceptance rule accepted the candidate: it is the next version.
    Accepted,

    // The candidate was evaluated and the rule rejected it.
    Rejected,

    // The proposal or its change was refused before evaluation: frozen, empty, outside the
    // version, unpredicted, or a document that does not compose.
    Refused,

    // The attempt reached its time bound, or the improver could not be reached.
    Inconclusive
}
