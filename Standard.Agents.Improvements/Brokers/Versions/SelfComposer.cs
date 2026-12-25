// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Improvements.Brokers.Sandboxes;
using Standard.Agents.Improvements.Models.Codes;
using Standard.Agents.Improvements.Models.Versions;
using Standard.Agents.Improvements.Services.Foundations.Codes;
using Standard.Agents.Tools;

namespace Standard.Agents.Improvements.Brokers.Versions;

// A version of an agent composed in code, turned into the shape the agent puts on to run it: its
// skill folders under a root, its own code compiled and wrapped as sandboxed tools, its brain.
internal sealed class SelfComposer
{
    private readonly ICodeService codeService;
    private readonly ISandboxBroker sandboxBroker;
    private readonly Dictionary<string, IReadOnlyList<ITool>> compiled = [];

    public SelfComposer(ICodeService codeService, ISandboxBroker sandboxBroker)
    {
        this.codeService = codeService;
        this.sandboxBroker = sandboxBroker;
    }

    public async ValueTask<AgentShape> ShapeAsync(
        ImprovementVersion version,
        string root,
        bool memoryDisabled,
        CancellationToken cancellationToken) =>
        new(
            SelfVersion.Folders(version, root),
            await ToolsAsync(version, cancellationToken),
            SelfVersion.Model(version),
            memoryDisabled);

    // Compiled once per version: a version is immutable, so its tools are too.
    private async ValueTask<IReadOnlyList<ITool>> ToolsAsync(
        ImprovementVersion version,
        CancellationToken cancellationToken)
    {
        if (version.Identity.Length > 0 && this.compiled.TryGetValue(version.Identity, out IReadOnlyList<ITool>? known))
        {
            return known;
        }

        CompiledCode? code = await this.codeService.CompileVersionAsync(version, cancellationToken);
        IReadOnlyDictionary<string, string> data = SelfVersion.Data(version);

        IReadOnlyList<ITool> tools = code is null
            ? []
            : [.. code.Tools.Select(tool => new SandboxTool(this.sandboxBroker, code, tool, data))];

        if (version.Identity.Length > 0)
        {
            this.compiled[version.Identity] = tools;
        }

        return tools;
    }
}
