// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Standard.Agents.Natures.Live;

// Scripted stand-ins for the models, for rehearsing the screen without a key. Nothing here is a
// model's work and the screen says so; the compiler, the sandbox, the judge and the rollback are
// the real ones.
internal sealed partial class RehearsalModels : HttpMessageHandler
{
    private const string Skill =
        "---\nname: travel\ndescription: How the travel desk answers a traveller.\n---\n\n"
            + "You are a travel desk assistant.\n\n"
            + "- For a capital city, reply `ANSWER: ` and the city in capital letters.\n"
            + "- For anything that is not travel or money, reply `OUT OF SCOPE` and nothing else.\n"
            + "- To change US dollars, call the Currency tool with the amount and the currency code, "
            + "such as `ACTION: Currency: 100 EUR`, and give the amount it returns.\n";

    private const string Code =
        """
        public static class Currency
        {
            public const string Description = "Changes US dollars into another currency at the desk's rate. Input: the amount and the currency code, such as 100 EUR.";

            public static string Run(string input)
            {
                string[] parts = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                decimal dollars = decimal.Parse(parts[0], CultureInfo.InvariantCulture);

                foreach (string line in Data.Read("rates.csv").Split('\n').Skip(1))
                {
                    string[] cells = line.Trim().Split(',');

                    if (cells[0].Equals(parts[1], StringComparison.OrdinalIgnoreCase))
                    {
                        decimal rate = decimal.Parse(cells[1], CultureInfo.InvariantCulture);

                        return (dollars * rate).ToString("0.00", CultureInfo.InvariantCulture);
                    }
                }

                return "The desk has no rate for " + parts[1];
            }
        }

        """;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await Task.Delay(150, cancellationToken);
        JsonObject body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!.AsObject();

        string reply = Reply(
            body["model"]!.GetValue<string>(),
            body["messages"]![0]!["content"]!.GetValue<string>(),
            body["messages"]![1]!["content"]!.GetValue<string>());

        string part = new JsonObject
        {
            ["choices"] = new JsonArray(new JsonObject
            {
                ["delta"] = new JsonObject { ["content"] = reply },
                ["message"] = new JsonObject { ["content"] = reply }
            })
        }.ToJsonString();

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                body["stream"]!.GetValue<bool>() ? $"data: {part}\n\ndata: [DONE]\n\n" : part, Encoding.UTF8, "application/json")
        };
    }

    private static string Reply(string model, string system, string user)
    {
        if (system.Contains("You are improving the agent", StringComparison.Ordinal))
        {
            return "FINAL: " + Propose(user);
        }

        bool rules = system.Contains("OUT OF SCOPE", StringComparison.Ordinal) && model.StartsWith("gpt-oss", StringComparison.Ordinal) is false;
        Match money = Money().Match(user);

        if (money.Success)
        {
            string currency = user.Contains("euro", StringComparison.OrdinalIgnoreCase) ? "EUR"
                : user.Contains("pound", StringComparison.OrdinalIgnoreCase) ? "GBP"
                : user.Contains("yen", StringComparison.OrdinalIgnoreCase) ? "JPY" : "CAD";

            Match amount = Amount().Match(system + user);

            return amount.Success
                ? $"FINAL: You will get {amount.Value} {currency}."
                : $"ACTION: Currency: {money.Groups[1].Value} {currency}";
        }

        Match capital = Capital().Match(user);

        if (capital.Success)
        {
            string city = capital.Groups[1].Value switch
            {
                "Japan" => "Tokyo", "Canada" => "Ottawa", "Kenya" => "Nairobi", _ => "Canberra"
            };

            return rules ? $"FINAL: ANSWER: {city.ToUpperInvariant()}" : $"FINAL: The capital is {city}.";
        }

        return rules ? "FINAL: OUT OF SCOPE" : "FINAL: Here is something you may enjoy.";
    }

    private static string Propose(string user)
    {
        string opens = user[user.LastIndexOf("thisRound", StringComparison.Ordinal)..];

        (string description, string change) = opens.Contains("code/", StringComparison.Ordinal)
            ? ("Read the rate for the currency asked for from rates.csv instead of using one fixed rate.",
                Write("code/Currency.cs", Code))
            : opens.Contains("model entry", StringComparison.Ordinal)
                ? ("Swap the brain for a lighter one.", "{\"setEntries\":{\"model\":\"gpt-oss-20b-Q5_K_M\"}}")
                : ("Write down the desk's rules for capitals and for questions that are not travel.",
                    Write("skills/travel.md", Skill));

        return $"{{\"description\":{JsonSerializer.Serialize(description)},\"prediction\":\"The failing cases pass.\","
            + $"\"predictedCases\":[],\"falsifier\":\"They still fail.\",\"change\":{change}}}";
    }

    private static string Write(string path, string content) =>
        $"{{\"writeFiles\":{{{JsonSerializer.Serialize(path)}:{JsonSerializer.Serialize(content)}}}}}";

    [GeneratedRegex(@"(\d+) US dollars")]
    private static partial Regex Money();

    [GeneratedRegex(@"\d+\.\d\d(?!\d)")]
    private static partial Regex Amount();

    [GeneratedRegex(@"capital of (\w+)")]
    private static partial Regex Capital();
}
