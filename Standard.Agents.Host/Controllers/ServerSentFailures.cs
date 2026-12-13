// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Standard.Agents.Models.Clients.Agents;
using Xeptions;

namespace Standard.Agents.Host.Controllers;

// A run that faults on the wire (SPEC.md §4.14.3). Once the first frame has gone the status line
// has gone with it, so a fault can only change how the stream ends: with one Error frame whose
// data is the reason and whose "failure:" field is the failure record (§3.6), never with the
// connection cut. A client that does not know the frame reads an early end, as it did before.
internal static class ServerSentFailures
{
    private static readonly string[] lineTerminators = ["\r\n", "\n", "\r"];

    private static readonly JsonSerializerOptions failureOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string ToErrorFrame(Exception fault) =>
        ToErrorFrame(FailureOf(fault));

    // A stop that was a fault (SPEC.md §4.10, v1.22) reaches the exposer as a Status event that
    // carries the failure, not as an exception; the stream still ends with the Error frame a
    // consumer switches on, built from that record.
    public static bool EndsTheStream(AgentStreamEvent streamEvent) =>
        streamEvent.Type is AgentStreamEventType.Status
            && streamEvent.Failure?.Code is AgentFailureCodes.DependencyFailed
                or AgentFailureCodes.RunFailed;

    // The failure record as a field of the frame whose event carries it (SPEC.md §3.6, §4.14),
    // so a consumer reading the Status frame that reports a stop has the code beside the words.
    public static void AppendFailure(StringBuilder frame, AgentStreamEvent streamEvent)
    {
        if (streamEvent.Failure is null)
        {
            return;
        }

        frame.Append("failure: ")
            .Append(JsonSerializer.Serialize(streamEvent.Failure, failureOptions))
            .Append('\n');
    }

    public static string ToErrorFrame(AgentFailure failure)
    {
        var frame = new StringBuilder("event: Error\n");

        foreach (string messageLine in failure.Message.Split(lineTerminators, StringSplitOptions.None))
        {
            frame.Append("data: ").Append(messageLine).Append('\n');
        }

        frame.Append("failure: ")
            .Append(JsonSerializer.Serialize(failure, failureOptions))
            .Append("\n\n");

        return frame.ToString();
    }

    // The category is the outermost exception's, which every layer already chose; the message is
    // the deepest sentence of the agent's own, which is the most specific one ("the brain answered
    // 502 Bad Gateway") and never a native exception's text.
    private static AgentFailure FailureOf(Exception fault)
    {
        AgentFailureCategory category = CategoryOf(fault);

        string code = category is AgentFailureCategory.Dependency
            or AgentFailureCategory.DependencyValidation
                ? AgentFailureCodes.DependencyFailed
                : AgentFailureCodes.RunFailed;

        return new AgentFailure(category, code, DeepestOwnMessageOf(fault));
    }

    private static AgentFailureCategory CategoryOf(Exception fault)
    {
        string name = fault.GetType().Name;

        return name switch
        {
            _ when name.EndsWith("DependencyValidationException", StringComparison.Ordinal) =>
                AgentFailureCategory.DependencyValidation,

            _ when name.EndsWith("ValidationException", StringComparison.Ordinal) =>
                AgentFailureCategory.Validation,

            _ when name.EndsWith("DependencyException", StringComparison.Ordinal) =>
                AgentFailureCategory.Dependency,

            _ => AgentFailureCategory.Service
        };
    }

    private static string DeepestOwnMessageOf(Exception fault)
    {
        string message = fault is Xeption ? fault.Message : "The run failed.";

        for (Exception? inner = fault.InnerException; inner is Xeption; inner = inner.InnerException)
        {
            message = inner.Message;
        }

        return message;
    }
}
