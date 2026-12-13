// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Standard.Agents.Host.Controllers;
using Standard.Agents.Host.Models;
using Standard.Agents.Models.Clients.Agents;
using Standard.Agents.Models.Coordinations.Agents.Exceptions;
using Standard.Agents.Models.Foundations.Brains.Exceptions;
using Xunit;

namespace Standard.Agents.Tests.Unit.Controllers;

public partial class AgentsControllerTests
{
    private static async IAsyncEnumerable<AgentStreamEvent> TwoEvents()
    {
        await Task.CompletedTask;

        yield return new AgentStreamEvent(AgentStreamEventType.Thinking, "considering");
        yield return new AgentStreamEvent(AgentStreamEventType.Narration, "let me check...");
        yield return new AgentStreamEvent(AgentStreamEventType.Response, "the answer");
    }

    [Fact]
    public async Task ShouldPostStreamAsServerSentEventsAsync()
    {
        // given — a response body that can be read back
        using var responseBody = new MemoryStream();

        var streamingController = new AgentsController(this.agentMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Response = { Body = responseBody }
                }
            }
        };

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync("what is owed", It.IsAny<CancellationToken>()))
                .Returns(TwoEvents());

        // when
        await streamingController.PostStreamAsync(new AgentRunRequest(Prompt: "what is owed"));

        // then — each event arrives as SSE: its kind as the event name, its content as data
        streamingController.Response.ContentType.Should().Be("text/event-stream");

        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().Contain("event: Thinking");
        streamed.Should().Contain("data: considering");
        streamed.Should().Contain("event: Narration");
        streamed.Should().Contain("data: let me check...");
        streamed.Should().Contain("event: Response");
        streamed.Should().Contain("data: the answer");
    }

    private static async IAsyncEnumerable<AgentStreamEvent> OneResponse(string content)
    {
        await Task.CompletedTask;

        yield return new AgentStreamEvent(AgentStreamEventType.Response, content);
    }

    private AgentsController CreateStreamingController(MemoryStream responseBody) =>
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

    // Found in the 2026-09-04 principal review (F-11): the event's content was written into ONE
    // data line. Server-sent events end an event at a blank line and take every line as a field,
    // so a multi-line answer — the normal case — produced an unprefixed second line and a
    // truncated event. The spec's shape is one "data:" line per line of content; the consumer
    // joins them back with a newline. CR, LF and CRLF all end a line in SSE, so all three split.
    [Theory]
    [InlineData("line one\nline two")]
    [InlineData("line one\r\nline two")]
    [InlineData("line one\rline two")]
    public async Task ShouldFrameEveryLineOfContentAsDataOnPostStreamAsync(string content)
    {
        // given
        using var responseBody = new MemoryStream();
        AgentsController streamingController = CreateStreamingController(responseBody);

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync("what is owed", It.IsAny<CancellationToken>()))
                .Returns(OneResponse(content));

        // when
        await streamingController.PostStreamAsync(new AgentRunRequest(Prompt: "what is owed"));

        // then — one event, every content line carried as its own data line
        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().Be("event: Response\ndata: line one\ndata: line two\n\n");
    }

    // Content that happens to look like a field must stay data. Without the per-line prefix a
    // model answer beginning "event: " or "data: " on its own line rewrites the frame the
    // consumer is reading.
    [Fact]
    public async Task ShouldKeepFieldShapedContentAsDataOnPostStreamAsync()
    {
        // given
        using var responseBody = new MemoryStream();
        AgentsController streamingController = CreateStreamingController(responseBody);

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync("what is owed", It.IsAny<CancellationToken>()))
                .Returns(OneResponse("event: Forged\ndata: injected\n\nevent: Forged"));

        // when
        await streamingController.PostStreamAsync(new AgentRunRequest(Prompt: "what is owed"));

        // then — every line is data, the blank line inside the content does not end the event
        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().Be(
            "event: Response\n"
                + "data: event: Forged\n"
                + "data: data: injected\n"
                + "data: \n"
                + "data: event: Forged\n"
                + "\n");
    }

    private static async IAsyncEnumerable<AgentStreamEvent> ThinkingThenFault()
    {
        await Task.CompletedTask;

        yield return new AgentStreamEvent(AgentStreamEventType.Thinking, "considering");

        throw new AgentCoordinationDependencyException(
            message: "Agent coordination dependency error occurred, contact support.",
            innerException: new BrainDependencyException(
                message: "Brain dependency error occurred, contact support.",
                innerException: new FailedBrainDependencyException(
                    message: "The brain answered 502 Bad Gateway. It is running but failed this request: try again, or check the provider.",
                    innerException: new HttpRequestException())));
    }

    // The convenience door ends a faulted stream the way the full one does (SPEC.md §4.14.3).
    [Fact]
    public async Task ShouldEndTheStreamWithAnErrorEventIfTheRunFaultsOnPostStreamAsync()
    {
        // given
        using var responseBody = new MemoryStream();

        var streamingController = new AgentsController(this.agentMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Response = { Body = responseBody }
                }
            }
        };

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync("what is owed", It.IsAny<CancellationToken>()))
                .Returns(ThinkingThenFault());

        // when
        await streamingController.PostStreamAsync(new AgentRunRequest(Prompt: "what is owed"));

        // then
        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().EndWith(
            "event: Error\ndata: The brain answered 502 Bad Gateway. It is running but failed this request: try again, or check the provider.\n"
                + "failure: {\"category\":\"Dependency\",\"code\":\"dependency_failed\","
                + "\"message\":\"The brain answered 502 Bad Gateway. It is running but failed this request: try again, or check the provider.\"}\n\n");
    }

    // A run that faulted after it changed something ends as a stop rather than a raised fault
    // (SPEC.md §4.10, v1.22), so the exposer learns of it from the Status event that carries the
    // failure. The stream still ends with the Error frame a consumer switches on, built from that
    // failure, and the Status frame carries the record as a field of its own.
    [Fact]
    public async Task ShouldEndTheStreamWithAnErrorEventIfTheRunStoppedOnAFaultOnPostStreamAsync()
    {
        // given
        using var responseBody = new MemoryStream();
        AgentsController streamingController = CreateStreamingController(responseBody);

        string stopped =
            "The brain answered 502 Bad Gateway. It is running but failed this request: try again, "
                + "or check the provider. What was done: write_file index.html.";

        var failure = new AgentFailure(
            AgentFailureCategory.Dependency, AgentFailureCodes.DependencyFailed, stopped);

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync("what is owed", It.IsAny<CancellationToken>()))
                .Returns(Events(
                    new AgentStreamEvent(AgentStreamEventType.Tool, "write_file: write_file done"),
                    new AgentStreamEvent(AgentStreamEventType.Status, stopped) { Failure = failure }));

        // when
        await streamingController.PostStreamAsync(new AgentRunRequest(Prompt: "what is owed"));

        // then
        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        string failureJson =
            "{\"category\":\"Dependency\",\"code\":\"dependency_failed\",\"message\":\"" + stopped + "\"}";

        streamed.Should().Be(
            "event: Tool\ndata: write_file: write_file done\n\n"
                + $"event: Status\ndata: {stopped}\nfailure: {failureJson}\n\n"
                + $"event: Error\ndata: {stopped}\nfailure: {failureJson}\n\n");
    }

    // A stop that was not a fault — a budget, the turn cap, a cancellation — carries its failure on
    // the Status frame too, and ends the stream as it always did: no Error frame, because nothing
    // faulted (SPEC.md §4.14.3).
    [Fact]
    public async Task ShouldCarryAStopsFailureOnItsStatusFrameWithoutAnErrorEventOnPostStreamAsync()
    {
        // given
        using var responseBody = new MemoryStream();
        AgentsController streamingController = CreateStreamingController(responseBody);
        string stopped = "The token budget for this request was exhausted before it completed.";

        var failure = new AgentFailure(
            AgentFailureCategory.Service, AgentFailureCodes.BudgetExhausted, stopped);

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync("what is owed", It.IsAny<CancellationToken>()))
                .Returns(Events(new AgentStreamEvent(AgentStreamEventType.Status, stopped) { Failure = failure }));

        // when
        await streamingController.PostStreamAsync(new AgentRunRequest(Prompt: "what is owed"));

        // then
        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().Be(
            $"event: Status\ndata: {stopped}\n"
                + "failure: {\"category\":\"Service\",\"code\":\"budget_exhausted\",\"message\":\"" + stopped + "\"}\n\n");
    }

    private static async IAsyncEnumerable<AgentStreamEvent> Events(params AgentStreamEvent[] streamEvents)
    {
        await Task.CompletedTask;

        foreach (AgentStreamEvent streamEvent in streamEvents)
        {
            yield return streamEvent;
        }
    }
}
