// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Attempts;

public enum AcceptanceClause
{
    // Accepted: a case the parent failed in every run passes in every run.
    Quality,

    // Accepted: cheaper by the threshold in time or tokens in every run, passing no fewer.
    Efficiency,

    // Rejected: a required test failed.
    RequiredTestsFailed,

    // Rejected: a case the parent held was lost in some run.
    Regression,

    // Rejected: a gain seen in some runs and not in others.
    Inconsistent,

    // Rejected: nothing improved.
    NoGain
}
