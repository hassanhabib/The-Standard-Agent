// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Xeptions;

namespace Standard.Agents.Improvements.Models.Exceptions;

public class InvalidHistoryOrchestrationException : Xeption
{
    public InvalidHistoryOrchestrationException(string message)
        : base(message)
    { }

    public InvalidHistoryOrchestrationException(string message, Exception innerException)
        : base(message, innerException)
    { }
}
