// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Models.Codes;
using Standard.Agents.Tools;

namespace Standard.Agents.Improvements.Brokers.Sandboxes;

// One tool of the agent's own code, as the loop sees it: an ordinary tool, held to the perimeter
// like any other, whose every call runs in the sandbox. A failure is an observation the agent
// reads, not a fault in the host.
internal sealed class SandboxTool : ITool
{
    private readonly ISandboxBroker sandboxBroker;
    private readonly CompiledCode code;
    private readonly CodeTool tool;
    private readonly IReadOnlyDictionary<string, string> data;

    public SandboxTool(
        ISandboxBroker sandboxBroker,
        CompiledCode code,
        CodeTool tool,
        IReadOnlyDictionary<string, string> data)
    {
        this.sandboxBroker = sandboxBroker;
        this.code = code;
        this.tool = tool;
        this.data = data;
    }

    public string Name => this.tool.Name;

    public string Description => this.tool.Description;

    public async ValueTask<string> ExecuteAsync(string input)
    {
        SandboxResult result = await this.sandboxBroker.RunAsync(
            this.code, this.tool.Name, input, this.data, CancellationToken.None);

        return result.Succeeded ? result.Output : $"{this.tool.Name} failed: {result.Output}";
    }
}
