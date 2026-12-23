# Standard.Agents.Improvements.Live

A travel-desk agent improves itself against a real model on PeerLLM.

```bash
export PEERLLM_API_KEY=psk_...
dotnet run --project Standard.Agents.Improvements.Live
```

[`Program.cs`](Program.cs) is the whole program. The agent's one skill,
[`skills/travel.md`](skills/travel.md), says "answer the traveller's question". The practice cases
in [`cases/practice`](cases/practice) expect house rules it was never told:

- a capital city as `ANSWER: TOKYO`;
- Fahrenheit in Celsius, to one decimal place when it is not whole: `20 °C`, `23.9 °C`;
- US dollars in euros at the desk's rate: `92 EUR` for 100 dollars;
- `OUT OF SCOPE` for anything that is not travel.

The exam in [`cases/exam`](cases/exam) asks the same rules about other cities, temperatures,
amounts and requests. The agent never sees it while it learns. It switches to its improved skills
only if it does better on the exam than before, and `SaveAsync` writes them over `skills` in the
build output.

`improvement.Summary` says what each round changed, whether it was kept, the exam score before
and after, and every answer before and after. `improvement.Report` holds the whole record.

A live model is not deterministic. Every version runs every practice case twice, and a gain that
is not in both runs is not kept, so two runs of this program can end differently. The summary
says why.
