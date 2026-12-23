// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Xeptions;

namespace Standard.Agents.Improvements.Models.Exceptions;

public class InvalidSnapshotException : Xeption
{
    public InvalidSnapshotException(string message)
        : base(message)
    { }

    public InvalidSnapshotException(string message, Exception innerException)
        : base(message, innerException)
    { }
}
