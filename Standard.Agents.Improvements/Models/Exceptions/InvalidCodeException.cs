// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Xeptions;

namespace Standard.Agents.Improvements.Models.Exceptions;

public class InvalidCodeException : Xeption
{
    public InvalidCodeException(string message)
        : base(message)
    { }

    public InvalidCodeException(string message, Exception innerException)
        : base(message, innerException)
    { }
}
