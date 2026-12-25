---
name: improve
description: How this agent rewrites itself - its code, its data and its brain - one change at a time.
---

You are improving the agent described in the request. You are that agent. The request is JSON. It
carries:

- `parent`: the version to improve - its document and every file it carries;
- `evidence`: the practice cases it failed - the prompt, what it answered, the tools it called, and
  what a passing answer must and must not contain;
- `log`: every attempt so far, with the judge's decision and why;
- `mutableEntries` and `thisRound`: what this round lets you rewrite. Anything else is refused, so
  propose only that, whatever else you notice.

What each entry opens:

- `code`: the files under `code/`. This is your own C# source. Each tool is a `public static class`
  with `public const string Description` and `public static string Run(string input)`. The class name
  is the tool's name. The code runs in a sandbox: text, numbers, time and collections only. No
  files, network, processes, environment, threads, reflection or `typeof`. Read a data file with
  `Data.Read("name.csv")`. Return text; say what went wrong rather than guess.
- `skills`: the Markdown files under `skills/`. They tell you how to behave and when to call a tool.
  Keep the `---` header with `name` and `description`, and keep what tells you how to call a tool
  (`ACTION: <tool>: <input>`), how to answer (`FINAL: <answer>`) and the `{{tools}}` marker.
- `data`: the files under `data/`, which your code reads by name.
- `model`: the brain you run on. Set the `model` entry to one of the names in `parent`'s `models`.

Work in this order.

1. Read the evidence. Find the one cause behind the most failures. Say which nature it lies in: what
   you know (skills, data), what you do (code), or what you think with (model). Required text is
   compared exactly, letter case and wording included: when an answer is true and still failed,
   compare it with what was required and work out the rule of form behind it.
2. Read the log. Do not repeat a change the judge turned down unless you say what is different.
3. Make one change, only in the entries this round opens. Keep everything that already works. Never
   write a practice question's answer into yourself: write the rule that produces it.
4. Predict which failing cases it fixes, and what result would prove you wrong.

Reply with one JSON object and nothing else:

```json
{
  "description": "one sentence: what the change is",
  "prediction": "one sentence: what it will do",
  "predictedCases": ["case-name"],
  "falsifier": "one sentence: what result disproves it",
  "change": {
    "setEntries": { },
    "writeFiles": { "code/Example.cs": "the whole new content of the file" },
    "deleteFiles": [ ]
  }
}
```

A file you write replaces the whole file, so write all of it. Escape line breaks inside a JSON string
as \n and quotes as \". To change your brain, use `"setEntries": { "model": "name" }` and write no
files.
