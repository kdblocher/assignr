# Assignr Import

A single-purpose .NET 8 CLI that imports game schedules from Arbiter, GameOfficials, or GotSport exports, applies source-specific transforms, deduplicates against Assignr, and exports to either Assignr's API or Assignr-compatible CSV.

## Pipeline Overview
1. **Import** – `Import.*` modules normalize each upstream feed into `GameInput` records.
2. **Transform** – `Transform.*` modules split games, adjust venues, infer patterns, and enrich metadata.
3. **Plan & Dedupe** – `Pipeline.run` optionally resolves leagues/venues, fetches existing Assignr games, and pairs potential duplicates.
4. **Export** – either `Export.Assignr` (direct API) or `Export.AssignrCsv` (CSV suitable for Assignr upload).

The flow is orchestrated from `Program.fs` → `Pipeline.run`. Inspect `AssignrImport.fsproj` for module order.

## Prerequisites
- .NET 8 SDK
- Assignr API credentials (client id/secret) with access to the target site.
- Source exports: Arbiter TXT, GameOfficials CSV, or GotSport CSV.

## Setup
1. Copy `.env.example` to `.env` (or export the variables manually) and fill in `ASSIGNR_CLIENT_ID` / `ASSIGNR_CLIENT_SECRET`.
2. Restore tools/dependencies:
   ```bash
   dotnet restore
   ```

## Usage
You can call the CLI directly or rely on the helper scripts after setting an `IMPORT_FILE` path.

### Direct CLI invocation
```bash
dotnet run -- \
  --client-id="$ASSIGNR_CLIENT_ID" \
  --client-secret="$ASSIGNR_CLIENT_SECRET" \
  --site-id=12345 \
  --league="League Name" \
  --import="/path/to/export.csv" \
  --import-kind=gotsport \
  --export-kind=assignr-csv \
  --assignments=none \
  --include-unassigned=true \
  --tz=America/Chicago
```
See `Cli.fs` for the full set of switches (`--venue`, `--csv-output`, `--dedup`, etc.).

#### Helpful flags
- `--canonicalize-venues=true` fetches Assignr venues once and fuzzy-maps imported venue strings to canonical names before dedupe/export.

### Helper scripts
Each `run.*.sh` script now expects `ASSIGNR_CLIENT_ID`, `ASSIGNR_CLIENT_SECRET`, and an `IMPORT_FILE` specific to that importer. Example:
```bash
IMPORT_FILE="$HOME/Downloads/Schedule.txt" ./run.arbiter.sh
```
The scripts primarily document the recommended flags per source—customize as needed.

## Packaging / Distribution
To share binaries without requiring `dotnet run`, publish a self-contained build:
```bash
dotnet publish -c Release -r osx-arm64 --self-contained true
```
Swap the runtime identifier (`-r`) for your target platform(s). You can also add a local `dotnet tool` manifest (`dotnet new tool-manifest`) if you plan to distribute the CLI as a dotnet tool.

## Development Notes
- Logging lives in `Logging.fs`; logs are timestamped, secrets masked.
- HTTP helpers (`Http.fs`, `AssignrApi.fs`) centralize Assignr communication.
- Ongoing cleanup tasks are tracked in `TODO.md`.

Feel free to open PRs or issues for additional importers or exporters.
