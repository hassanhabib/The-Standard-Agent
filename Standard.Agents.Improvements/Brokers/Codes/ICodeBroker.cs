// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Codes;

namespace Standard.Agents.Improvements.Brokers.Codes;

// The compiler the agent's own code goes through (SPEC.md §4.17). It compiles; it runs nothing.
public interface ICodeBroker
{
    ValueTask<CompiledCode> CompileAsync(
        IReadOnlyDictionary<string, string> sources,
        CancellationToken cancellationToken);
}
