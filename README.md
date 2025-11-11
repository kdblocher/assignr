# Assignr Import

Assignr Import is a command-line app that helps import schedules from Arbiter, GameOfficials, or GotSport into Assignr.
Point it at one of those exports and it will tidy the data, remove duplicates,
then upload directly to Assignr or produce a CSV you can import yourself.

## Quick Start

**Requirements**

- .NET 8 SDK
- Assignr API credentials (client id and secret)
- A schedule export from Arbiter (TXT), GameOfficials (CSV), or GotSport (CSV)

**1. Configure credentials**

```
cp .env.example .env
```

Fill in `ASSIGNR_CLIENT_ID` and `ASSIGNR_CLIENT_SECRET`, or export them in your shell.

**2. Restore dependencies**

```
dotnet restore
```

**3. Run the import**

```
dotnet run --project src/AssignrImport.fsproj -- \
  --client-id="$ASSIGNR_CLIENT_ID" \
  --client-secret="$ASSIGNR_CLIENT_SECRET" \
  --site-id=12345 \
  --league="My League" \
  --import="/path/to/export.csv" \
  --import-kind=gotsport \
  --export-kind=assignr-csv \
  --assignments=none \
  --include-unassigned=true \
  --tz=America/Chicago
```

Pick the `--import-kind` that matches your export (arbiter | gameofficials | gotsport) and choose whether you want a CSV (`--export-kind=assignr-csv`) or direct API upload (`--export-kind=assignr-api`).

### Helpful Flags

- `--venue="Venue Name"` – force every row to use the same Assignr venue.
- `--canonicalize-venues=true` – fetches venues from Assignr and fuzzy-matches your venue text before export.
- `--assignments=me --my-name="Your Name"` – only keep your name in the crew assignments.
- `--dedup=false` – skip duplicate detection if you want to re-import everything.

### Shortcut Scripts

The repo includes sample scripts (`run.arbiter.sh`, `run.gotsport.sh`, etc.). Set `ASSIGNR_CLIENT_ID`, `ASSIGNR_CLIENT_SECRET`, and `IMPORT_FILE`, then run the script for your source:

```
IMPORT_FILE="$HOME/Downloads/Game Officials Export.csv" ./run.soccerplanet.sh
```
