# ms2ex-file-ingest

Standalone metadata ingest tool for [ms2ex](../ms2ex). Extracted from
[Maple2](https://github.com/AngeloTadeucci/Maple2)'s `Maple2.File.Ingest` and
rewritten to write **directly to Redis** in Erlang External Term Format —
replacing the old pipeline (`Maple2.File.Ingest` → MySQL → ms2ex-file → Redis).

```
client files (m2d) → ms2ex-file-ingest → Redis → ms2ex
```

## Requirements

- .NET SDK 8.0 (see below), or Docker if you prefer to run in a container
- a running Redis on `localhost:6379` (any instance works; the Docker setup
  below ships one)
- MapleStory 2 client data folder containing:
  - `Xml.m2d`
  - `Server.m2d` ([download](https://github.com/Zintixx/MapleStory2-XML/releases/latest))
  - `Resource/Exported.m2d` (from the game client; a flat copy next to the
    other files also works — only needed for map ingestion)

## Install .NET

The repo pins the SDK in `.tool-versions` (8.0.424).

With [mise](https://mise.jdx.dev/):

```bash
mise install        # from the repo root, picks up .tool-versions
```

With [asdf](https://asdf-vm.com/):

```bash
asdf plugin add dotnet
asdf install
```

Verify with `dotnet --version` (mise/asdf activate it per-directory).

## Run the ingest

```bash
cp .env.example .env
# edit MS2_DATA_FOLDER to point at your client folder

dotnet run --project src
```

The tool reads `.env` from the repo root; Redis defaults to `localhost:6379`
(the Docker setup below publishes the same port, so both run environments
target the same database).

Force a full re-write even when source data is unchanged:

```bash
dotnet run --project src -- --drop-data
```

Legacy `shop_merat.xml` rows keep their `visible` attribute on the entry:
`visible: false` rows are part of the document, and the market consumer
filters them when it builds the catalog.

### Probes

Inspect raw client data without touching Redis:

```bash
dotnet run --project src -- --probe-skill <id,id>   # levels/motions/attacks per skill
dotnet run --project src -- --probe-effects <id,id> # additional-effect documents
dotnet run --project src -- --probe-source <id>     # reverse lookup: what references an effect
dotnet run --project src -- --probe-ticks           # skills whose effects tick
dotnet run --project src -- --probe-map <id>        # raw SpawnPointNPC entities of a map
dotnet run --project src -- --probe-conditions <id,id> # script talk-gating conditions per state
```

(`--probe-map` needs `Resource/Exported.m2d`.)

### Dry run

Write the encoded ETF blobs to a local directory instead of Redis:

```bash
dotnet run --project src -- --dry-run ./ingest-dry-run
```

## Run with Docker (alternative)

The compose file mounts the source into an SDK container — there is no image
build step, so the container always runs the current checkout. Build
artifacts (`obj/`, `bin/`) and the NuGet cache live in named volumes, keeping
root-owned files out of the host tree.

```bash
# ingest everything into Redis
docker compose run --rm ms2ex-file-ingest

# force re-write even when source data is unchanged
docker compose run --rm ms2ex-file-ingest --drop-data

# inspect documents without touching Redis
# (with --dry-run, copy the blobs out of the container afterwards)
docker compose run --rm ms2ex-file-ingest --dry-run /tmp/ingest-dry-run
docker compose cp ms2ex-file-ingest:/tmp/ingest-dry-run ./ingest-dry-run
```

All probe flags work the same way, e.g.
`docker compose run --rm ms2ex-file-ingest --probe-skill 20000001`.

Incremental behavior: each set carries a CRC32C checksum over its encoded
documents (stored in the Redis hash `ingest:checksum`). Re-runs skip sets whose
source data is unchanged.

## Environment variables

| Variable          | Default     | Description                          |
|-------------------|-------------|--------------------------------------|
| `MS2_DATA_FOLDER` | (required)  | Game client data folder              |
| `LANGUAGE`        | `en`        | Locale for localized strings         |
| `REDIS_HOST`      | `localhost` | Redis host                           |
| `REDIS_PORT`      | `6379`      | Redis port                           |
| `REDIS_PASSWORD`  |             | Redis password                       |

On host runs these come from `.env` in the repo root; in Docker, compose
provides them.

## What gets ingested

Only metadata actually consumed by ms2ex:

| Redis set            | Count (approx) | Contents                                        |
|----------------------|----------------|-------------------------------------------------|
| `item:<id>`          | ~35k           | slots, limits, options, functions, box contents |
| `npc:<id>`           | ~7.5k          | basic/class/level, model, stats                 |
| `skill:<id>`         | ~10k           | properties, per-level data, motion properties   |
| `additional-effect:` | ~14.5k         | buff properties, shield, status values          |
| `quest:<id>`         | ~3k + index    | quest metadata, rewards, conditions, quest index |
| `script:<id>`        | ~3.5k          | npc/quest talk scripts: states, contents, buttons, per-state talk-gating conditions |

### The script docs' `conditions` block

`npcScriptCondition_Final.xml` / `QuestScriptCondition_final.xml` (Server.m2d)
gate which talk states a character may see. Their rows ride along in the
`script:<id>` document as `conditions: %{state_id => condition}`, present only
for owners that carry condition rows. A state missing from the map is
unrestricted; a `nil` field inside a condition imposes no constraint:

```
conditions: %{
  30 => %{
    job: [60, 70],                        # allowed job codes
    quest_started: %{50001533 => false},  # quest must (not) be started
    quest_completed: %{50001533 => true}, # quest must (not) be completed
    items: [%{item_id: 40000000, amount: 1, required: true}],
    buff: %{value: 123, required: true},  # buff must (not) be held
    meso: %{value: 10000, required: true},# meso must (not) be >= value
    level: %{value: 30, required: true},  # level must (not) be >= value
    achieve_completed: %{value: 500, required: true},
    death_penalty: false,                 # death penalty must be active
    in_guild: false,                      # character must be in a guild
    maid: %{authority, expired, ready_to_pay, closeness_rank,
           closeness_time, mood_time, days_before_expired},
    wedding: %{user_state, has_reservation, marriage_days,
               hall_state, cooling_off},
  }
}
```

A `required: false` negates the assertion ("quest must NOT be started", "level
must be below the value"). The maid and wedding blocks mirror the raw rows;
the reference talk flow does not evaluate them yet.
| `table:<filename>`   | 13             | userstat, job, exp, itemoption\*, magicpath, drop tables, chatemoticon, nametagsymbol, server.constants |
| `map:<id>`           | ~1.2k          | boundings, spawns, portals (merged xblock data) |

Values are ETF-encoded terms with atom keys, decoded by ms2ex at boot via
`:erlang.binary_to_term/1`.

> **Note on OTP version**: the map encoding follows OTP 28's layout
> (`SMALL_MAP_EXT` with a uint32 arity). The consuming Elixir node must run
> OTP >= 28.

## Development

Run the tests on the host:

```bash
dotnet test tests/ms2ex-file-ingest.Tests.csproj
```

or without a host .NET SDK:

```bash
docker run --rm -v "$PWD":/src -w /src mcr.microsoft.com/dotnet/sdk:8.0 \
    dotnet test tests/ms2ex-file-ingest.Tests.csproj
```

The `EtfWriter` is verified byte-for-byte against fixtures generated by real
`term_to_binary/1`; `tests/verify_etf.exs` structurally decodes emitted blobs.
