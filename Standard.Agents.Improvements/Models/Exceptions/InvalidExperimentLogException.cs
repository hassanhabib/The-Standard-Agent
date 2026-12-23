// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Xeptions;

namespace Standard.Agents.Improvements.Models.Exceptions;

public class InvalidExperimentLogException : Xeption
{
    public InvalidExperimentLogException(string message)
        : base(message)
    { }

    public InvalidExperimentLogException(string message, Exception innerException)
        : base(message, innerException)
    { }
}
