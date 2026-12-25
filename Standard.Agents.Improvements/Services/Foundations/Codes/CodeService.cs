// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using Standard.Agents.Brokers.Loggings;
using Standard.Agents.Improvements.Brokers.Codes;
using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Models.Codes;
using Standard.Agents.Improvements.Models.Exceptions;
using Standard.Agents.Improvements.Models.Versions;

namespace Standard.Agents.Improvements.Services.Foundations.Codes;

public partial class CodeService : ICodeService
{
    private readonly ICodeBroker codeBroker;
    private readonly ILoggingBroker loggingBroker;
    private readonly IReadOnlyList<string> reservedToolNames;

    public CodeService(
        ICodeBroker codeBroker,
        ILoggingBroker loggingBroker,
        IReadOnlyList<string>? reservedToolNames = null)
    {
        this.codeBroker = codeBroker;
        this.loggingBroker = loggingBroker;
        this.reservedToolNames = reservedToolNames ?? [];
    }

    public ValueTask<CompiledCode?> CompileVersionAsync(
        ImprovementVersion version,
        CancellationToken cancellationToken) =>
        TryCatch(async () =>
        {
            ValidateVersion(version);
            IReadOnlyDictionary<string, string> sources = SelfVersion.Code(version);

            if (sources.Count == 0)
            {
                return null;
            }

            CompiledCode code = await this.codeBroker.CompileAsync(sources, cancellationToken);
            ValidateCompiled(code);
            ValidateToolNames(code);

            return code;
        });

    private static void ValidateVersion(ImprovementVersion version)
    {
        if (version is null)
        {
            throw new InvalidCodeException(message: "The version whose code is compiled is required.");
        }
    }

    private static void ValidateCompiled(CompiledCode code)
    {
        if (code.Problems.Count > 0)
        {
            throw new InvalidCodeException(
                message: $"The code was refused before it ran: {string.Join("; ", code.Problems)}.");
        }
    }

    private void ValidateToolNames(CompiledCode code)
    {
        string? taken = code.Tools
            .Select(tool => tool.Name)
            .FirstOrDefault(name => this.reservedToolNames.Contains(name, StringComparer.OrdinalIgnoreCase));

        if (taken is not null)
        {
            throw new InvalidCodeException(
                message: $"The code declares a tool named '{taken}', and a tool of the host already holds that name.");
        }
    }
}
