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
using Standard.Agents.Models.Coordinations.Agents.Exceptions;
using Standard.Agents.Models.Foundations.Brains.Exceptions;
using Standard.Agents.Models.Orchestrations.Agents.Exceptions;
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

    private static async IAsyncEnumerable<AgentStreamEvent> FaultAfter(
        AgentStreamEvent streamEvent,
        Exception fault)
    {
        await Task.CompletedTask;

        yield return streamEvent;

        throw fault;
    }

    // The brain answered 502 after the stream had begun: the localized sentence sits at the
    // bottom of the categorized chain, under the coordination and foundation wrappers.
    private static Exception CreateBrainAnsweredWithErrorFault() =>
        new AgentCoordinationDependencyException(
            message: "Agent coordination dependency error occurred, contact support.",
            innerException: new BrainDependencyException(
                message: "Brain dependency error occurred, contact support.",
                innerException: new FailedBrainDependencyException(
                    message: "The brain answered 502 Bad Gateway. It is running but failed this request: try again, or check the provider.",
                    innerException: new HttpRequestException())));

    // A stream that has begun has sent its success line, so a fault can only change how it
    // ends (SPEC.md §4.14.3). It ends with one Error frame carrying the failure, never with the
    // connection cut, so the consumer reads why rather than "the other side closed".
    [Fact]
    public async Task ShouldEndTheStreamWithAnErrorEventIfTheRunFaultsOnPostStreamAsync()
    {
        // given
        using var responseBody = new MemoryStream();
        AgentsV1Controller streamingController = CreateStreamingController(responseBody);

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync(It.IsAny<PromptRequest>(), It.IsAny<CancellationToken>()))
                .Returns(FaultAfter(
                    new AgentStreamEvent(AgentStreamEventType.Thinking, "considering"),
                    CreateBrainAnsweredWithErrorFault()));

        // when
        await streamingController.PostStreamAsync(CreateFullRequest());

        // then
        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().Be(
            "event: Thinking\ndata: considering\n\n"
                + "event: Error\ndata: The brain answered 502 Bad Gateway. It is running but failed this request: try again, or check the provider.\n"
                + "failure: {\"category\":\"Dependency\",\"code\":\"dependency_failed\","
                + "\"message\":\"The brain answered 502 Bad Gateway. It is running but failed this request: try again, or check the provider.\"}\n\n");
    }

    [Fact]
    public async Task ShouldEndTheStreamWithARunFailedEventIfTheRunFaultsInItsOwnServiceOnPostStreamAsync()
    {
        // given
        using var responseBody = new MemoryStream();
        AgentsV1Controller streamingController = CreateStreamingController(responseBody);

        var serviceFault =
            new AgentOrchestrationServiceException(
                message: "Agent orchestration service error occurred, contact support.",
                innerException: new FailedAgentOrchestrationServiceException(
                    message: "Failed agent orchestration service error occurred, contact support.",
                    innerException: new InvalidOperationException("a native detail")));

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync(It.IsAny<PromptRequest>(), It.IsAny<CancellationToken>()))
                .Returns(FaultAfter(
                    new AgentStreamEvent(AgentStreamEventType.Thinking, "considering"),
                    serviceFault));

        // when
        await streamingController.PostStreamAsync(CreateFullRequest());

        // then — the deepest sentence of the implementation's own, never the native text
        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().EndWith(
            "event: Error\ndata: Failed agent orchestration service error occurred, contact support.\n"
                + "failure: {\"category\":\"Service\",\"code\":\"run_failed\","
                + "\"message\":\"Failed agent orchestration service error occurred, contact support.\"}\n\n");

        streamed.Should().NotContain("a native detail");
    }

    private static async IAsyncEnumerable<AgentStreamEvent> CallerLeavesAfterFirstEvent(
        CancellationTokenSource callerConnection)
    {
        await Task.CompletedTask;

        yield return new AgentStreamEvent(AgentStreamEventType.Thinking, "considering");

        await callerConnection.CancelAsync();

        throw new OperationCanceledException(callerConnection.Token);
    }

    // A caller who left is not written to: there is no one to read the error (SPEC.md §4.14.3).
    [Fact]
    public async Task ShouldNotWriteAnErrorEventIfTheCallerLeftOnPostStreamAsync()
    {
        // given
        using var responseBody = new MemoryStream();
        using var callerConnection = new CancellationTokenSource();
        AgentsV1Controller streamingController = CreateStreamingController(responseBody);
        streamingController.HttpContext.RequestAborted = callerConnection.Token;

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync(It.IsAny<PromptRequest>(), It.IsAny<CancellationToken>()))
                .Returns(CallerLeavesAfterFirstEvent(callerConnection));

        // when
        await streamingController.PostStreamAsync(CreateFullRequest());

        // then
        string streamed = System.Text.Encoding.UTF8.GetString(responseBody.ToArray());

        streamed.Should().Be("event: Thinking\ndata: considering\n\n");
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
        AgentsV1Controller streamingController = CreateStreamingController(responseBody);

        string stopped =
            "The brain answered 502 Bad Gateway. It is running but failed this request: try again, "
                + "or check the provider. What was done: write_file index.html.";

        var failure = new AgentFailure(
            AgentFailureCategory.Dependency, AgentFailureCodes.DependencyFailed, stopped);

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync(It.IsAny<PromptRequest>(), It.IsAny<CancellationToken>()))
                .Returns(Events(
                    new AgentStreamEvent(AgentStreamEventType.Tool, "write_file: write_file done"),
                    new AgentStreamEvent(AgentStreamEventType.Status, stopped) { Failure = failure }));

        // when
        await streamingController.PostStreamAsync(CreateFullRequest());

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
        AgentsV1Controller streamingController = CreateStreamingController(responseBody);
        string stopped = "The token budget for this request was exhausted before it completed.";

        var failure = new AgentFailure(
            AgentFailureCategory.Service, AgentFailureCodes.BudgetExhausted, stopped);

        this.agentMock.Setup(agent =>
            agent.StreamPromptAsync(It.IsAny<PromptRequest>(), It.IsAny<CancellationToken>()))
                .Returns(Events(new AgentStreamEvent(AgentStreamEventType.Status, stopped) { Failure = failure }));

        // when
        await streamingController.PostStreamAsync(CreateFullRequest());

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
