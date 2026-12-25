# Standard.Agents.Natures.Live

One agent rewrites itself across its three natures while a judge it cannot reach decides what stays.

```bash
export PEERLLM_API_KEY=psk_...
cd Standard.Agents.Natures.Live
dotnet run
```

Open the address it prints to watch. [`Program.cs`](Program.cs) is the whole program.

The agent works a travel desk, and starts out bad at it in two ways:

- **Data.** [`skills/travel.md`](skills/travel.md) never says that a capital is answered as
  `ANSWER: TOKYO`, or that anything but travel and money is `OUT OF SCOPE`.
- **Code.** [`code/Currency.cs`](code/Currency.cs) multiplies every amount by 0.90, whatever the
  currency. The desk's real rates are in [`data/rates.csv`](data/rates.csv), which it does not read.

Its **brain** is one model, and it may swap it for the others it was offered. The first round opens its
data, the second its code, the third its brain. Every version runs the six practice cases twice in the
sandbox. One that beats the version before it is promoted. One that does not is rolled back. At the end
the first and last versions sit an exam the agent never saw.

| Option | What it does |
| --- | --- |
| `--rounds Data,Code,Brain,All` | what each round opens |
| `--brain`, `--brains a,b` | the model it starts on, and the ones it may swap to |
| `--port 8099` | where the screen is served |
| `--stay` | keep the screen up when the run ends |
| `--rehearse` | scripted models, no key and no network; the screen says so |

Each run is saved in `runs/`: `screen.html` replays it in any browser, with `events.json`,
`summary.txt` and `log.md` beside it. Every version is kept in `versions/`.

A live model is not deterministic and a network of hosts is sometimes busy, so two runs can end
differently. What is on the screen is what happened.
