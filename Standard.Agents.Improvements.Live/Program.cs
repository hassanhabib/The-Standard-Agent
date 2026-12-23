// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

// A travel-desk agent improves itself against LLooMA (SPEC.md §4.16). Its one skill says
// "answer the traveller's question". The practice cases expect house rules it was never told:
// capitals as "ANSWER: TOKYO", Fahrenheit in Celsius to one decimal, euros at the desk's rate,
// and "OUT OF SCOPE" for anything that is not travel. The exam asks the same rules about other
// cities, temperatures, amounts and requests, and it never sees the exam while it learns.

using Standard.Agents;

string key = Environment.GetEnvironmentVariable("PEERLLM_API_KEY")
    ?? throw new InvalidOperationException("Set PEERLLM_API_KEY.");

var agent = new StandardAgent()
    .Brain("https://api.peerllm.com/v1/", key, "LLooMA2.0", temperature: 0)
    .Skills("skills")
    .Practice("cases/practice")   // what it learns from
    .Exam("cases/exam");          // what it never sees while learning

var before = await agent.RunAsync("What is the capital of Japan?");
Console.WriteLine(before.Result);

Improvement improvement = await agent.RecursiveImproveAsync(rounds: 3);
Console.WriteLine(improvement.Summary);

var after = await agent.RunAsync("What is the capital of Japan?");
Console.WriteLine(after.Result);

await improvement.SaveAsync();    // write the better skills to disk
