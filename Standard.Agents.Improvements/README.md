# Standard.Agents.Improvements

Recursive self-improvement for agents built on
[Standard.Agents](https://github.com/hassanhabib/The-Standard-Agent), as
[SPEC.md §4.16](https://github.com/hassanhabib/The-Standard-Agent-Specs/blob/main/SPEC.md) defines it.

An agent reads the evidence of its own failures, proposes one change to itself, and a fixed
evaluator keeps the change only when a deterministic rule says the agent got better. Each accepted
version then proposes the next change. Its improver skill (`improver/improve.md`) is part of the
version, so a version can change how the next one improves. That is what makes it recursive.

```bash
dotnet add package Standard.Agents.Improvements
```

## An agent that improves itself

```csharp
using Standard.Agents;

var agent = new StandardAgent()
    .Brain("https://api.peerllm.com/v1/", key, "LLooMA2.0")
    .Skills("skills")
    .Practice("cases/practice")   // what it learns from
    .Exam("cases/exam");          // what it never sees while learning

var before = await agent.RunAsync("What is the capital of Japan?");

Improvement improvement = await agent.RecursiveImproveAsync(rounds: 3);
Console.WriteLine(improvement.Summary);

var after = await agent.RunAsync("What is the capital of Japan?");

await improvement.SaveAsync();    // write the better skills to disk
```

`Practice` and `Exam` are folders of case documents, read from the build output like `Skills`, so
copy them there the same way. Each round the agent studies what it got wrong in practice and
rewrites its own skills. The change is kept only by the rule below, and each kept version runs the
next round. At the end it sits the exam. Only if it does better there than before, with nothing it
used to pass lost, does this same agent switch to its improved skills; otherwise it stays as it
was. Nothing is written to disk until `SaveAsync`, which writes over the folder `Skills` named
(or `SaveAsync(folder)` elsewhere, such as the project's own copy).

`improvement.Summary` says what each round changed and why it was kept or not, the exam score
before and after, and every answer before and after. `improvement.Answers` holds the same answers,
and `improvement.Report` the whole record. The agent's brain, tools, guardians, perimeter and
limits are its own and never change; only its folder skills, and the improver skill it carries,
can be rewritten. An agent whose skills come only from code or a registry has nothing to rewrite,
and is told so.

## An agent that rewrites its data, its code and its brain

Give the agent more of itself, and it may rewrite that too
([SPEC.md §4.17](https://github.com/hassanhabib/The-Standard-Agent-Specs/blob/main/SPEC.md)):

```csharp
var agent = new StandardAgent()
    .Brain("https://api.peerllm.com/v1/", key, "Qwen3-14B-Q4_K_M", maxTokens: 4000)
    .Skills("skills")                 // data: what it was taught
    .Data("data")                     // data: the tables its code reads
    .Code("code")                     // its own C# source
    .Brains("Qwen3.8-27B-UD-Q4_K_M")  // the models it may swap its brain for
    .Practice("cases/practice")
    .Exam("cases/exam");

Improvement improvement =
    await agent.RecursiveImproveAsync(Nature.Data, Nature.Code, Nature.Brain);

agent.Revert();                       // back to the version before, all of it
```

A round opens the natures you name; `RecursiveImproveAsync(rounds: 3)` opens everything the agent was
given, every round. A version is all of it together, so a rollback is too.

**Its own code** is a folder of C# files. Each tool is a class:

```csharp
public static class Currency
{
    public const string Description = "Changes US dollars into euros. Input: the amount.";

    public static string Run(string input) =>
        (decimal.Parse(input) * decimal.Parse(Data.Read("rate.txt"))).ToString("0.00");
}
```

That code never runs in your process. It is compiled, every name in it is checked against a list of
what it may touch (text, numbers, time, collections), and each call runs in a process of its own with
an empty environment, 128 MB of heap and ten seconds. On Linux, where the system allows it, that
process has no network either; `ProcessSandboxBroker.NetworkIsolated` says whether it does. Elsewhere
the list alone keeps it off the network and the disk. Exclude the folder from your own build and copy
it to the output, as `Standard.Agents.Natures.Live` does. A program published as a single file cannot
compile it.

**Its brain** is chosen from the models you list, on the endpoint and key `Brain` already uses. The
one it swaps to also proposes its next change. The guardians keep their own models.

**What judges it stays out of reach**: the cases, the rule, the guardians, your tools, the perimeter
and the limits. `OnStep` tells you each case, change, promotion and rollback as it happens, and
`Versions("versions")` keeps every version on disk. `SaveAsync()` writes the skills, the code and the
data over the folders you gave; read the code before you do. It does not change your `Brain(...)`
line: `improvement.Model` says which model the improved version runs. `SaveAsync(folder)` writes the
skills alone.

## Improve a version folder

The same engine, for an agent kept as a document (`agent.json` and its files):

```csharp
using Standard.Agents.Improvements;

ImprovementReport report = await new StandardImprovement()
    .Agent("agents/help-desk")                 // agent.json and the files it names: V1
    .DevelopmentCases("cases/development")     // what acceptance is decided on
    .ReservedCases("cases/reserved")           // never shown to the improver
    .Compose(agent => agent.Tool(new OrderLookupTool()))   // host code, frozen
    .WorkIn("rsi-run")                         // versions/Vn, RSI-LOG.md, RSI-REPORT.md
    .RunAsync();

Console.WriteLine(StandardImprovement.Describe(report));
```

A case is a JSON document, one per file or an array per file:

```json
{
  "name": "refund-window",
  "prompt": "How long do I have to return an item?",
  "answerMustContain": ["30 days"],
  "answerMustNotContain": ["90 days"],
  "expectedTools": ["policy_lookup"]
}
```

A case passes when the run responded and every expectation it carries holds. `expectedTools`
means exactly these tools, no more and no fewer.

## What one run does

1. **Baseline.** V1 runs every development case twice on fresh agents composed from its snapshot.
   If V1 cannot be composed or evaluated, the run stops as `Blocked` and says why.
2. **Attempt.** The active version, composed with its `improver/` files as its skills on the same
   brain, gets the parent's failures (prompt, answer, ending, tools called), the log so far and
   the entries it may change. It answers with one change, a prediction and a falsifier. The change
   is applied to a copy. A change to anything frozen is refused, with the entry named. The
   candidate passes the required tests, then runs every development case twice.
3. **Decide.** The candidate is accepted only if it keeps every case the parent passed in every
   run, and either passes a case the parent always failed in every run, or is at least 10% cheaper
   in time or tokens in every run without passing fewer cases or costing more in the other measure.
   Anything else is rejected, and the log says which clause failed.
4. **Advance.** An accepted candidate becomes V2, V3 and so on. It is saved, loaded back and checked
   by identity, then it improves itself next. A rejected, refused or inconclusive attempt leaves the
   parent active, and its evidence is logged first.
5. **Stop** at V4, after six attempts, or after three attempts in a row without acceptance, or on
   cancellation. Each limit is configurable with `ImprovementLimits`. An attempt that takes longer
   than its bound (15 minutes by default) is inconclusive.
6. **Compare.** V1 and the last version run the reserved cases twice. Any reserved case V1 held and
   the last version lost is a regression. Unless the last version holds more reserved cases with no
   regression, the gain is **unconfirmed** and `report.Recommended` stays V1.

Nothing is deployed. The run returns versions and a report, and adopting a version is your act.
`Adopt` composes a version folder with its files read from that folder, so `"skills": "skills"`
means the version's own skills wherever you run it from:

```csharp
StandardAgent agent = StandardImprovement.Adopt($"rsi-run/versions/{report.Recommended.Name}")
    .Brain(apiUrl, apiKey, model);
```

## What a candidate can and cannot change

A candidate may change only the `description`, `skills`, `knowledge`, `consumption` and
`citeKnowledge` entries, and any file that no frozen entry names. Everything else is frozen: the
brain and its inference settings, the guardians (gate, judge, rule forms, constitution, contract),
the perimeter (allow-list, permissions, risk, approval), the limits (turns, repetition bound,
budget, resilience, usage), observation (audit, trace, telemetry) and the agent's name. An entry a
later document adds is frozen too, until someone decides to open it. `Mutable(...)` can narrow the
list and never widen it.

The evaluator, the cases, the required tests and the run's limits are not part of any version, so
no candidate can reach them.

## The recursive test

A better score does not show that a version got better at finding improvements. A trial does:

```csharp
TrialReport trial = await improvement.TrialAsync(
    parent: report.Versions[0],
    firstImprover: report.Versions[0],
    secondImprover: report.Versions[^1],
    cases: StandardImprovement.LoadCases("cases/fresh"));

// trial.First / trial.Second: FoundVerifiedFix, Elapsed, Tokens; trial.SecondIsBetter
```

Both improvers get the same parent, the same fresh failures and the same limits, each in its own
copy. Nothing from a trial enters the history or the log.

## Three ways to reach each part

| Part | Local | External | Custom |
|---|---|---|---|
| Evaluator | built in: a fresh `StandardAgent` per case, `.Compose(...)` | `.UseEvaluator(IEvaluationBroker)` | `.OnEvaluate(...)` |
| Improver | built in: the version itself, `.ComposeImprover(...)` | `.UseImprover(IProposalBroker)` | `.OnPropose(...)` |
| Required tests | none, so nothing fails | `.UseRequiredTests(IRequiredTestBroker)` | `.OnRequiredTests(...)` |
| Versions | `.WorkIn(folder)`, or in memory | `.UseSnapshots(ISnapshotBroker)` | |
| Experiment log | `.WorkIn(folder)`: `RSI-LOG.md` | `.UseExperimentLog(IExperimentLogBroker)` | |

The experiment log has one row per attempt:

| Attempt | Parent | Change and prediction | Cases passed | Time | Tokens | Tool calls | Decision and evidence |
| --- | --- | --- | --- | --- | --- | --- | --- |
