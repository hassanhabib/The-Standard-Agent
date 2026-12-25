// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

// One agent rewrites itself across its three natures (SPEC.md §4.17): its data, its own code and
// its brain. A judge it cannot reach runs every new version in a sandbox, promotes one that beats
// the version before it and rolls back one that does not. Open the address it prints to watch.
//
//   PEERLLM_API_KEY=... dotnet run                    real models
//   dotnet run -- --rehearse                          scripted models, and the screen says so

using Standard.Agents;
using Standard.Agents.Natures.Live;

bool rehearse = args.Contains("--rehearse");
string start = Option("--brain", "Qwen3-14B-Q4_K_M");
string[] others = Option("--brains", "LLooMA2.0,gpt-oss-20b-Q5_K_M").Split(',');
Nature[] rounds = [.. Option("--rounds", "Data,Code,Brain").Split(',').Select(Enum.Parse<Nature>)];

string key = rehearse
    ? "rehearsal"
    : Environment.GetEnvironmentVariable("PEERLLM_API_KEY")
        ?? throw new InvalidOperationException("Set PEERLLM_API_KEY, or pass --rehearse for scripted models.");

using var screen = new Screen(rehearse, start, others, int.Parse(Option("--port", "8099")));

var agent = new StandardAgent()
    .Brain("https://api.peerllm.com/v1/", key, start, temperature: 0, maxTokens: 4000, timeoutSeconds: 300)
    .Resilience(retries: 4)          // a dropped call is not the version's failure
    .WithoutMemory()
    .Skills("skills")                // its data: what it was taught
    .Data("data")                    //           and the tables it reads
    .Code("code")                    // its own code
    .Brains(others)                  // the brains it may swap to
    .Practice("cases/practice")      // what it learns from
    .Exam("cases/exam")              // what it never sees while learning
    .Versions("versions")
    .OnStep(screen.Show);

if (rehearse)
{
    agent.Http(() => new RehearsalModels());
}

Improvement improvement = await agent.RecursiveImproveAsync(rounds[0], rounds[1..]);

Console.WriteLine();
Console.WriteLine(improvement.Summary);
Console.WriteLine(screen.Save(improvement));

if (args.Contains("--stay"))
{
    Console.WriteLine("Press Enter to close the screen.");
    Console.ReadLine();
}

string Option(string name, string fallback)
{
    int index = Array.IndexOf(args, name);

    return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
}
