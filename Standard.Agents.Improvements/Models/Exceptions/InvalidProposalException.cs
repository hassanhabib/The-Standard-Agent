// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Xeptions;

namespace Standard.Agents.Improvements.Models.Exceptions;

public class InvalidProposalException : Xeption
{
    public InvalidProposalException(string message)
        : base(message)
    { }

    public InvalidProposalException(string message, Exception innerException)
        : base(message, innerException)
    { }
}
