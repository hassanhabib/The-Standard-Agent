# A fleet of agents

One image, one agent per container, each agent a document in [agents/](agents). The image is
`Standard.Agents.Host`, published as `ghcr.io/hassanhabib/standard-agents-host`
([docs/hosting.md](../docs/hosting.md#in-a-container)).

| Agent | Port | What it shows |
|---|---|---|
| `scout` | 5101 | Knowledge recalled, a rule gate, redaction, an audit trail |
| `ranger` | 5102 | Knowledge recalled, a rule gate |
| `warden` | 5103 | A stricter gate (`password`, `secret`), redaction, an audit trail |

## Bring it up

```bash
export PEERLLM_API_KEY=...        # never commit it
docker compose up -d
```

The key reaches the containers' environment and nowhere else: the documents name it as
`${PEERLLM_API_KEY}`, and the host places it when the document composes. Each host answers
`GET /api/home` once it stands.

| Variable | Default | What it sets |
|---|---|---|
| `PEERLLM_API_KEY` | required | The model key every agent uses |
| `PEERLLM_MODEL` | `LLooMA2.0` | The model the documents name as `${PEERLLM_MODEL}` |
| `STANDARD_AGENT_VERSION` | `latest` | The image tag: a release such as `6.0.0`, or `edge` for `main` |
| `STUDIO_ORIGIN` | `https://hassanhabib.github.io` | The page origin the hosts answer from the browser |
| `FLEET_API_KEY` | none | When set, every agent route wants it as `X-Api-Key` |

When the image cannot be pulled, compose builds it from this repository instead, so the fleet
also stands on a machine with no registry access.

## More agents

**A different agent** is a document and four lines. Write `agents/scout2.json` (any agent
document; name the key as `${PEERLLM_API_KEY}`), then add to `compose.yaml`:

```yaml
  scout2:
    <<: *agent
    volumes: [ "./agents/scout2.json:/agent/agent.json:ro" ]
    ports: [ "5104:8080" ]
```

**Many copies of one agent** come from the `squad` service, on ports 5201 up:

```bash
docker compose --profile squad up -d --scale squad=20
```

## Watch them on the map

In the Agent Studio's **Live Fleet**, watch each host by name and address, such as
`http://<machine>:5101`. A host on another machine stands beyond the walls. The Studio's web
build on GitHub Pages reaches the hosts straight from the browser, which is what
`STUDIO_ORIGIN` is for, and an `https` page can only reach an `https` host; the desktop app and
`npm run dev` reach them through their own process and need nothing.

`docker compose down` stops the fleet.
