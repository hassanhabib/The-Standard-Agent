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

    public static string ToErrorFrame(Exception fault)
    {
        AgentFailure failure = FailureOf(fault);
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
