# Assignr Import

Assignr Import is a command-line app that helps import schedules from Arbiter, GameOfficials, GotSport, or an Alliance friendlies grid into Assignr.
Point it at one of those exports and it will tidy the data, remove duplicates,
then upload directly to Assignr or produce a CSV you can import yourself.

## Quick Start

**Requirements**

- .NET 11 SDK
- Assignr API credentials (client id and secret)
- A schedule export from Arbiter (TXT), GameOfficials (CSV), GotSport (CSV), or an Alliance friendlies grid (CSV)

**Configure credentials**

```
cp .env.example .env
```

Fill in `ASSIGNR_CLIENT_ID` and `ASSIGNR_CLIENT_SECRET`, or export them in your shell. Non-secret defaults will be captured in `assignr.config.yaml` the first time you run the importer interactively.

**Run one of the helper scripts**

Each script is tuned for one importer. Set your environment variables (or add them to `.env`) and run the script that matches your export:

```
# Arbiter example
SITE_ID=12345 LEAGUE_NAME="IHSA" IMPORT_FILE="$HOME/Downloads/Schedule.txt" \
./run.arbiter.sh
```

```
# GotSport example
SITE_ID=12345 LEAGUE_NAME="My Tournament" IMPORT_FILE="$HOME/Downloads/Schedule.csv" \
./run.gotsport.sh
```

```
# GameOfficials example
SITE_ID=12345 LEAGUE_NAME="Soccer Planet" \
IMPORT_FILE="$HOME/Downloads/Game Officials Export.csv" \
./run.soccerplanet.sh
```

### Helpful Flags (customize inside the scripts)

- `--venue="Venue Name"` – force every row to use the same Assignr venue.
- `--canonicalize-venues=true` – fetches venues from Assignr and fuzzy-matches imported venue text.
- `--assignments=me --my-name="Your Name"` – only keep your name in the crew assignments.
- `--dedup=false` – skip duplicate detection if you want to re-import everything.
- `--publish=true` – publish games created with `--export-kind=assignr-api` (default: unpublished).

## Configuration + Interactive CLI

Non-secret defaults live in `assignr.config.yaml` at the repo root (change the location with `ASSIGNR_CONFIG_FILE`). Running `dotnet run --project src/AssignrImport.fsproj --` (or any helper script) resolves values in this order:

1. CLI flags such as `--site-id=...`
2. `assignr.config.yaml`
3. Environment variables (only `ASSIGNR_CLIENT_ID` / `ASSIGNR_CLIENT_SECRET`)
4. Built-in defaults (e.g., timezone)

If something is still missing, the CLI prompts you. Enum inputs render numbered options (`1) Arbiter`, `2) GameOfficials`, `3) GotSport`, `4) Alliance`), booleans use `Y/N`, and secrets are masked while you type—they are *not* written to disk. Every non-secret answer you provide is immediately saved back into `assignr.config.yaml`, so even if you cancel partway through, earlier responses are preserved for next time. Add `--non-interactive` if you are scripting or running in CI and prefer the fail-fast behavior. You can also edit `assignr.config.yaml` by hand to seed or tweak defaults.
