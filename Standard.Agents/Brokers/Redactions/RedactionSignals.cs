// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.RegularExpressions;
using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Loggings;

namespace Standard.Agents.Brokers.Redactions;

// Redacted (SPEC.md §4.14.2): which labels were tokenized before the Brain saw them, said on the
// run's stream once per model call. Labels only, ever: a signal is observability, and a value the
// redaction withheld from the Brain must not reach the stream instead.
//
// A label is read off the token the rules mint, {{LABEL_N}}. A token of any other shape comes
// from a host's own redaction delegate, which may spell its tokens however it likes, so it is
// reported as REDACTED rather than echoed: an unknown token is the one place a value could hide.
internal static class RedactionSignals
{
    private const string UnlabelledToken = "REDACTED";

    private static readonly Regex labelledToken =
        new(@"^\{\{(?<label>[A-Za-z][A-Za-z0-9_]*?)_\d+\}\}$", RegexOptions.CultureInvariant);

    public static ValueTask SignalAsync(IReadOnlyDictionary<string, string> vault)
    {
        if (vault.Count == 0 || AgentRun.Current is not AgentRun run)
        {
            return ValueTask.CompletedTask;
        }

        IReadOnlyList<string> labels = [.. vault.Keys.Select(LabelOf).Distinct(StringComparer.Ordinal)];

        return run.SignalAsync(
            $"redacted: {string.Join(", ", labels)}",
            new AgentSignal(AgentSignalKind.Redacted, labels));
    }

    private static string LabelOf(string token)
    {
        Match match = labelledToken.Match(token);

        return match.Success ? match.Groups["label"].Value : UnlabelledToken;
    }
}
