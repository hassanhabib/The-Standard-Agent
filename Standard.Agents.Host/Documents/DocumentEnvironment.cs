// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Standard.Agents.Models.Clients.Agents.Exceptions;

namespace Standard.Agents.Host.Documents;

/// <summary>
/// One image serves every agent, and the document it serves is mounted rather than baked, so
/// the secrets a document needs - a model key above all - arrive in the environment, never in
/// the file. A string value may name a variable as <c>${NAME}</c>; the host places the
/// variable's value there before the document composes. Values are placed as JSON values, never
/// spliced into the text, so a key carrying a quote or a slash cannot reshape the document.
/// </summary>
public static partial class DocumentEnvironment
{
    public static string Expand(string documentJson, Func<string, string?> lookUp)
    {
        JsonNode? document = JsonNode.Parse(documentJson);

        if (document is null || documentJson.Contains("${", StringComparison.Ordinal) is false)
        {
            return documentJson;
        }

        return ExpandNode(document, lookUp)!.ToJsonString();
    }

    private static JsonNode? ExpandNode(JsonNode? node, Func<string, string?> lookUp)
    {
        switch (node)
        {
            case JsonObject jsonObject:
                foreach (string key in jsonObject.Select(property => property.Key).ToList())
                {
                    jsonObject[key] = ExpandNode(jsonObject[key], lookUp);
                }

                return jsonObject;

            case JsonArray jsonArray:
                for (int index = 0; index < jsonArray.Count; index++)
                {
                    jsonArray[index] = ExpandNode(jsonArray[index], lookUp);
                }

                return jsonArray;

            case JsonValue jsonValue when jsonValue.TryGetValue(out string? text):
                return JsonValue.Create(ExpandText(text, lookUp));

            default:
                return node?.DeepClone();
        }
    }

    // An unset variable is refused by name, never placed as an empty string: an empty key fails
    // much later, at the first prompt, and far less clearly.
    private static string ExpandText(string text, Func<string, string?> lookUp) =>
        Reference().Replace(text, match =>
            lookUp(match.Groups["name"].Value)
                ?? throw new InvalidAgentConfigurationException(
                    $"The agent document names the environment variable {match.Groups["name"].Value}, "
                        + "which is not set."));

    [GeneratedRegex(@"\$\{(?<name>[A-Za-z_][A-Za-z0-9_]*)\}")]
    private static partial Regex Reference();
}
