set -euo pipefail

: "${ASSIGNR_CLIENT_ID:?ASSIGNR_CLIENT_ID not set}"
: "${ASSIGNR_CLIENT_SECRET:?ASSIGNR_CLIENT_SECRET not set}"
: "${IMPORT_FILE:?IMPORT_FILE not set (path to your GameOfficials export)}"
: "${SITE_ID:?SITE_ID not set (Assignr site id)}"
: "${LEAGUE_NAME:?LEAGUE_NAME not set}"
: "${VENUE_NAME:?VENUE_NAME not set}"

INCLUDE_UNASSIGNED="${INCLUDE_UNASSIGNED:-true}"
DEDUP="${DEDUP:-true}"
TZ="${TZ:-America/Chicago}"
EXPORT_KIND="${EXPORT_KIND:-assignr-csv}"
CANONICALIZE_VENUES="${CANONICALIZE_VENUES:-false}"

ASSIGNR_CLIENT_ID="$(printf %s "$ASSIGNR_CLIENT_ID" | tr -d '\r')"
ASSIGNR_CLIENT_SECRET="$(printf %s "$ASSIGNR_CLIENT_SECRET" | tr -d '\r')"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

dotnet run --project src/AssignrImport.fsproj -- \
  --client-id="$ASSIGNR_CLIENT_ID" \
  --client-secret="$ASSIGNR_CLIENT_SECRET" \
  --import="$IMPORT_FILE" \
  --import-kind=gameofficials \
  --export-kind="$EXPORT_KIND" \
  --site-id="$SITE_ID" \
  --league="$LEAGUE_NAME" \
  --venue="$VENUE_NAME" \
  --include-unassigned="$INCLUDE_UNASSIGNED" \
  --dedup="$DEDUP" \
  --canonicalize-venues="$CANONICALIZE_VENUES" \
  --tz="$TZ"
