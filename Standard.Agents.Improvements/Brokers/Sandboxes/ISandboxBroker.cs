// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Codes;

namespace Standard.Agents.Improvements.Brokers.Sandboxes;

// Where the agent's own code runs (SPEC.md §4.17): never in the host's process.
public interface ISandboxBroker
{
    ValueTask<SandboxResult> RunAsync(
        CompiledCode code,
        string tool,
        string input,
        IReadOnlyDictionary<string, string> data,
        CancellationToken cancellationToken);
}
