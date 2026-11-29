// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Standard.Agents.Host.Controllers.V1;
using Standard.Agents.Host.Models.V1;
using Standard.Agents.Models.Clients.Agents;
using Xunit;

namespace Standard.Agents.Tests.Unit.Controllers.V1;

public partial class AgentsV1ControllerTests
{
    private static async IAsyncEnumerable<AgentStreamEvent> TwoLineResponse()
    {
        await Task.CompletedTask;

        yield return new AgentStreamEvent(AgentStreamEventType.Thinking, "considering");
        yield return new AgentStreamEvent(AgentStreamEventType.Response, "line one\nline two");
    }

    private static async IAsyncEnumerable<AgentStreamEvent> SignalledStart()
    {
        await Task.CompletedTask;

        yield return new AgentStreamEvent(AgentStreamEventType.Status, "tool started: calculator")
        {
            Signal = new AgentSignal(AgentSignalKind.ToolStarted, ["calculator"], CallId: "call_7")
        };
    }

    private AgentsV1Controller CreateStreamingController(MemoryStream responseBody) =>
        new(this.agentMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Response = { Body = responseBody }
                }
            }
        };

    [Fact]
    public async Task ShouldPostStreamAsServerSentEventsAsync()
    {
        // given — the full request, streamed; a response body that can be read back
        using var responseBody = new MemoryStream();
        AgentsV1Controller streamingController = CreateStreamingController(responseBody);
        AgentRunRequestV1 request = CreateFullRequest();
        PromptRequest expectedPromptRequest = CreateExpectedPromptRequest();
        PromptRequest? actualPromptRequest = null;

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync(It.IsAny<PromptRequest>(), It.IsAny<CancellationToken>()))
                .Callback<PromptRequest, CancellationToken>((promptRequest, _) =>
                    actualPromptRequest = promptRequest)
                .Returns(TwoLineResponse());

        // when
        await streamingController.PostStreamAsync(request);

        // then — the whole wire reached the contract; each event is one SSE frame, every content
        // line its own data line (F-11 holds on this door too)
        streamingController.Response.ContentType.Should().Be("text/event-stream");
        actualPromptRequest.Should().BeEquivalentTo(expectedPromptRequest);

        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().Be(
            "event: Thinking\ndata: considering\n\n"
                + "event: Response\ndata: line one\ndata: line two\n\n");
    }

    // Signals cross HTTP too (SPEC.md §4.14.2): every door that yields events carries them. The
    // signal rides its Status frame as a field of its own, which a client that reads only the
    // event name and data ignores, as the SSE specification requires of an unknown field.
    [Fact]
    public async Task ShouldCarryASignalOnItsStatusFrameOnPostStreamAsync()
    {
        // given
        using var responseBody = new MemoryStream();
        AgentsV1Controller streamingController = CreateStreamingController(responseBody);

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync(It.IsAny<PromptRequest>(), It.IsAny<CancellationToken>()))
                .Returns(SignalledStart());

        // when
        await streamingController.PostStreamAsync(CreateFullRequest());

        // then
        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().Be(
            "event: Status\ndata: tool started: calculator\n"
                + "signal: {\"kind\":\"ToolStarted\",\"subjects\":[\"calculator\"],"
                + "\"callId\":\"call_7\",\"reason\":null}\n\n");
    }

    [Fact]
    public async Task ShouldReturnBadRequestOnPostStreamIfPromptIsEmptyAsync()
    {
        // given
        using var responseBody = new MemoryStream();
        AgentsV1Controller streamingController = CreateStreamingController(responseBody);
        var request = new AgentRunRequestV1 { Prompt = "", SessionId = "trip-3" };

        // when
        await streamingController.PostStreamAsync(request);

        // then
        streamingController.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        responseBody.Length.Should().Be(0);

        this.agentMock.Verify(agent =>
            agent.StreamPromptAsync(It.IsAny<PromptRequest>(), It.IsAny<CancellationToken>()),
                Times.Never);

        this.agentMock.VerifyNoOtherCalls();
    }
}
