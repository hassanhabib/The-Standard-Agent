// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Xeptions;

namespace Standard.Agents.Improvements.Models.Exceptions;

public class RequiredTestServiceException : Xeption
{
    public RequiredTestServiceException(string message, Exception innerException)
        : base(message, innerException)
    { }
}
