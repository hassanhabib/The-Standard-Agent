// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Codes;

/// <summary>One tool the agent's own code declares: a public static class with a Run method.</summary>
public sealed record CodeTool(string Name, string Description);
