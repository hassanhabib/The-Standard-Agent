# Standard.Agents.Improvements.Live

A live self-improvement run on a real model. The travel-desk agent in `demo/agent` is V1: one
skill that says "answer the traveller's question" and nothing more. The development cases ask
for three house rules it was never told:

- a capital city ends with `ANSWER: <CITY IN CAPITALS>`;
- a Fahrenheit temperature is given in Celsius as `<n> °C`;
- a request that is not about travel is answered `OUT OF SCOPE`.

The agent sees only its failures on the development cases. It proposes one change to itself, the
fixed evaluator runs every case twice on a fresh agent, and the change is kept only when the
acceptance rule in [SPEC.md §4.16](https://github.com/hassanhabib/The-Standard-Agent-Specs/blob/main/SPEC.md)
says the agent got better. The reserved cases ask the same rules about other cities, other
temperatures and other requests, and the improver never sees them. At the end they decide whether
the gain is confirmed.

## Run it

```bash
export PEERLLM_API_KEY=psk_...          # or: --key-file ~/peerllm-api-key.txt
dotnet run --project Standard.Agents.Improvements.Live -- --work rsi-run
```

Each row of `RSI-LOG.md` is printed as soon as it is written. When the run stops, the work folder
holds:

| Path | What it is |
| --- | --- |
| `rsi-run/RSI-LOG.md` | one row per attempt: change, prediction, cases passed, time, tokens, tool calls, decision |
| `rsi-run/RSI-REPORT.md` | the stop reason, the time between versions, the reserved comparison |
| `rsi-run/versions/Vn/` | every accepted version, `agent.json` and its files, as it ran |

The key is composed in by the host, so `versions/Vn/agent.json` keeps `${PEERLLM_API_KEY}` and no
version, log or report carries the key.

| Flag | Default | Meaning |
| --- | --- | --- |
| `--work <folder>` | `./rsi-run` | where versions and logs go; must be empty |
| `--key-file <path>` | `PEERLLM_API_KEY` | read the key from a file |
| `--attempts <n>` | 6 | stop after this many attempts |
| `--max-version <n>` | 4 | stop once this version is accepted |
| `<folder>` | `demo` | another demo: `agent/`, `cases/development/`, `cases/reserved/` |

`PEERLLM_API_URL` and `PEERLLM_MODEL` pick another endpoint and model. Exit `0` when at least
one version was accepted, `1` when V1 stands, `2` when the work folder is not empty, `3` with no
key.

A live model is not deterministic, which is why every version runs every case twice and a gain
that is not in both runs is rejected. Two runs of this demo can end differently. The log says why.
