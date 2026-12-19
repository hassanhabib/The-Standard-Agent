// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Xeptions;

namespace Standard.Agents.Improvements.Models.Exceptions;

public class InvalidAssessmentOrchestrationException : Xeption
{
    public InvalidAssessmentOrchestrationException(string message)
        : base(message)
    { }

    public InvalidAssessmentOrchestrationException(string message, Exception innerException)
        : base(message, innerException)
    { }
}
