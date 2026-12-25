// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Codes;

/// <summary>What one call into the sandbox returned: the tool's text, or why there is none.</summary>
public sealed record SandboxResult(bool Succeeded, string Output);
