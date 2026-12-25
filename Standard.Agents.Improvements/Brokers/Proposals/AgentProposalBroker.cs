// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json;
using System.Text.Json.Nodes;
using Standard.Agents.Improvements.Brokers.Versions;
using Standard.Agents.Improvements.Models.Proposals;
using Standard.Agents.Models.Clients.Agents;

namespace Standard.Agents.Improvements.Brokers.Proposals;

// The built-in improver: the improving version itself, composed from its snapshot with its
// improver/ files as its skills, on the same frozen brain (SPEC.md §4.16). The strategy it
// follows is Data the version carries (Invariant 2), so a proposal can change it: that is the
// recursive part. It keeps the brain and the limits and nothing else of the agent: it answers
// with a proposal, acts on nothing, and the guardians that screen the agent's answers are not
// screening a proposal. The request is the prompt, as JSON; the reply is read as JSON.
public sealed class AgentProposalBroker : IProposalBroker
{
    public const string ImproverFolder = "improver";

    private static readonly string[] keptEntries =
        ["brain", "nativeBrain", "nativeBrainAnthropic", "maxTurns", "budget", "usage", "resilience"];

    private static readonly JsonSerializerOptions jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly Func<StandardAgent, StandardAgent> compose;
    private readonly Func<string?, StandardAgent>? brainSource;

    public AgentProposalBroker(Func<StandardAgent, StandardAgent>? compose = null) =>
        this.compose = compose ?? (agent => agent);

    // An improver that thinks with an agent's brain rather than a document's: an agent composed in
    // code that improves itself carries its brain in code too. It is asked for the brain the
    // improving version runs, when a version may choose one (§4.17).
    internal AgentProposalBroker(Func<string?, StandardAgent> brainSource)
    {
        this.compose = agent => agent;
        this.brainSource = brainSource;
    }

    public async ValueTask<Proposal> ProposeAsync(
        ProposalRequest request,
        CancellationToken cancellationToken)
    {
        using var materialized = MaterializedVersion.Create(request.Improver, document =>
        {
            var improver = new JsonObject();

            foreach (string entry in keptEntries.Where(document.ContainsKey))
            {
                improver[entry] = document[entry]!.DeepClone();
            }

            improver["skills"] = ImproverFolder;

            return improver;
        });

        StandardAgent improver = this.brainSource is null
            ? this.compose(StandardAgent.FromJson(materialized.Document))
            : this.brainSource(SelfVersion.Model(request.Improver)).Skills(Path.Combine(materialized.Root, ImproverFolder));
        string prompt = JsonSerializer.Serialize(ProposalPrompt.From(request), jsonOptions);
        AgentRunStream stream = improver.RunStreamAsync(prompt, cancellationToken);
        int tokens = 0;

        await foreach (AgentStreamEvent streamEvent in stream.WithCancellation(cancellationToken))
        {
            if (streamEvent.Usage is not null)
            {
                tokens = streamEvent.Usage.TotalTokens;
            }
        }

        string reply = stream.Outcome.Result;
        int start = reply.IndexOf('{');
        int end = reply.LastIndexOf('}');

        if (start < 0 || end <= start)
        {
            throw new JsonException($"The improver's reply carried no JSON object: {reply}");
        }

        ProposalReply parsed =
            JsonSerializer.Deserialize<ProposalReply>(reply[start..(end + 1)], jsonOptions)
                ?? throw new JsonException("The improver's reply was null.");

        return new Proposal(
            parsed.Description ?? string.Empty,
            parsed.Prediction ?? string.Empty,
            parsed.PredictedCases ?? [],
            parsed.Falsifier ?? string.Empty,
            new ProposalChange(
                parsed.Change?.SetEntries,
                parsed.Change?.RemoveEntries,
                parsed.Change?.WriteFiles,
                parsed.Change?.DeleteFiles),
            tokens);
    }

    private sealed record ProposalReply(
        string? Description,
        string? Prediction,
        List<string>? PredictedCases,
        string? Falsifier,
        ChangeReply? Change);

    private sealed record ChangeReply(
        Dictionary<string, JsonNode?>? SetEntries,
        List<string>? RemoveEntries,
        Dictionary<string, string>? WriteFiles,
        List<string>? DeleteFiles);

    private sealed record ProposalPrompt(
        object Parent,
        IEnumerable<object> Log,
        IEnumerable<CaseEvidence> Evidence,
        IReadOnlyList<string> MutableEntries,
        string ThisRound)
    {
        public static ProposalPrompt From(ProposalRequest request) =>
            new(
                new
                {
                    name = request.Parent.Name,
                    document = JsonNode.Parse(request.Parent.Document),
                    files = request.Parent.Files
                },
                request.Log.Select(record => (object)new
                {
                    attempt = record.Number,
                    parent = record.Parent,
                    change = record.Change,
                    prediction = record.Prediction,
                    decision = record.Decision.ToString(),
                    evidence = record.Evidence
                }),
                request.Evidence,
                request.MutableEntries,
                Describe(request.MutableEntries));

        // Said last and in words: a model reads a list of entries and then changes something else.
        private static string Describe(IReadOnlyList<string> entries) =>
            "This round you may change only: " + string.Join("; ", entries.Select(entry => entry switch
            {
                SelfVersion.ModelEntry => "the model entry, set to one of the models listed",
                SelfVersion.SkillsEntry or SelfVersion.CodeEntry or SelfVersion.DataEntry => $"files under {entry}/",
                _ => $"the {entry} entry"
            })) + ".";
    }
}
