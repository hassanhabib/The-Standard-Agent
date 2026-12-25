// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

namespace Standard.Agents.Improvements.Models.Codes;

/// <summary>The agent's own code, compiled and never loaded into the process that compiled it.</summary>
/// <param name="Tools">The tools the code declares, read from the source without running it.</param>
/// <param name="Image">The console program the sandbox runs.</param>
/// <param name="Problems">Why it cannot run: what did not compile, and what it may not touch.</param>
public sealed record CompiledCode(
    IReadOnlyList<CodeTool> Tools,
    byte[] Image,
    IReadOnlyList<string> Problems);
