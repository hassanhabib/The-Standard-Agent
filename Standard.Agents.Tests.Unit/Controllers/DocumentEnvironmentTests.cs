// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json.Nodes;
using FluentAssertions;
using Standard.Agents.Host.Documents;
using Standard.Agents.Models.Clients.Agents.Exceptions;
using Xunit;

namespace Standard.Agents.Tests.Unit.Controllers;

// One image serves every agent, and the document it serves is mounted, not baked: the key the
// document needs arrives in the container's environment, never in the file.
public class DocumentEnvironmentTests
{
    private static readonly Dictionary<string, string> environment = new()
    {
        ["PEERLLM_API_KEY"] = "psk-\"quoted\"|&/key",
        ["PEERLLM_MODEL"] = "LLooMA2.0"
    };

    private static string? LookUp(string name) =>
        environment.TryGetValue(name, out string? value) ? value : null;

    [Fact]
    public void ShouldPlaceEnvironmentValuesWhereTheDocumentNamesThem()
    {
        // given
        string documentJson =
            """
            {
              "name": "scout",
              "brain": { "apiUrl": "https://api.peerllm.com/v1/", "apiKey": "${PEERLLM_API_KEY}", "model": "${PEERLLM_MODEL}" },
              "ruleGate": [ "password", "model ${PEERLLM_MODEL}" ],
              "maxTurns": 4
            }
            """;

        // when
        JsonNode actualDocument = JsonNode.Parse(DocumentEnvironment.Expand(documentJson, LookUp))!;

        // then — a value is placed as a value, so a key with quotes or slashes cannot break out
        actualDocument["brain"]!["apiKey"]!.GetValue<string>().Should().Be("psk-\"quoted\"|&/key");
        actualDocument["brain"]!["model"]!.GetValue<string>().Should().Be("LLooMA2.0");
        actualDocument["ruleGate"]![1]!.GetValue<string>().Should().Be("model LLooMA2.0");
        actualDocument["name"]!.GetValue<string>().Should().Be("scout");
        actualDocument["maxTurns"]!.GetValue<int>().Should().Be(4);
    }

    [Fact]
    public void ShouldRefuseADocumentThatNamesAnUnsetVariable()
    {
        // given
        string documentJson = """{ "brain": { "apiKey": "${MISSING_KEY}" } }""";

        // when
        Action expandAction = () => DocumentEnvironment.Expand(documentJson, LookUp);

        // then — named, never quietly empty: an empty key fails much later and far less clearly
        expandAction.Should().Throw<InvalidAgentConfigurationException>()
            .WithMessage("*MISSING_KEY*");
    }

    [Fact]
    public void ShouldLeaveADocumentWithoutReferencesAsItIs()
    {
        // given
        string documentJson = """{ "name": "ranger", "telemetry": "cost $5" }""";

        // when
        JsonNode actualDocument = JsonNode.Parse(DocumentEnvironment.Expand(documentJson, LookUp))!;

        // then
        actualDocument["telemetry"]!.GetValue<string>().Should().Be("cost $5");
    }
}
