// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Standard.Agents.Models.Clients.Agents;

namespace Standard.Agents.Host.Controllers;

// A signal on the wire (SPEC.md §4.14.2): the Status frame that voices a decision carries it as a
// "signal:" field holding one line of JSON. The SSE specification has a client ignore a field it
// does not know, so a consumer that reads only the event name and its data reads exactly what it
// read before, and one that wants the decision as data reads it beside the prose.
internal static class ServerSentSignals
{
    private static readonly JsonSerializerOptions signalOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    public static void AppendSignal(StringBuilder frame, AgentStreamEvent streamEvent)
    {
        if (streamEvent.Signal is null)
        {
            return;
        }

        frame.Append("signal: ")
            .Append(JsonSerializer.Serialize(streamEvent.Signal, signalOptions))
            .Append('\n');
    }
}
