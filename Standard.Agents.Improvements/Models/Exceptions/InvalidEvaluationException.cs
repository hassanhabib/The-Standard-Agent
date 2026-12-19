// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Xeptions;

namespace Standard.Agents.Improvements.Models.Exceptions;

public class InvalidEvaluationException : Xeption
{
    public InvalidEvaluationException(string message)
        : base(message)
    { }

    public InvalidEvaluationException(string message, Exception innerException)
        : base(message, innerException)
    { }
}
