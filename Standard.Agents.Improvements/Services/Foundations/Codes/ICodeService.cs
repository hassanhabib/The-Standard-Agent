// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Codes;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Foundations.Codes;

public interface ICodeService
{
    /// <summary>
    /// The version's own code, compiled; null when it carries none. Code that does not compile,
    /// touches what it may not, or takes a name the host's tools hold is refused.
    /// </summary>
    ValueTask<CompiledCode?> CompileVersionAsync(ImprovementVersion version, CancellationToken cancellationToken);
}
