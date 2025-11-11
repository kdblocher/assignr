set -euo pipefail

: "${ASSIGNR_CLIENT_ID:?ASSIGNR_CLIENT_ID not set}"
: "${ASSIGNR_CLIENT_SECRET:?ASSIGNR_CLIENT_SECRET not set}"
: "${IMPORT_FILE:?IMPORT_FILE not set (path to your Arbiter export)}"
: "${SITE_ID:?SITE_ID not set (Assignr site id)}"
: "${LEAGUE_NAME:?LEAGUE_NAME not set}"

ASSIGNMENTS="${ASSIGNMENTS:-me}"
INCLUDE_UNASSIGNED="${INCLUDE_UNASSIGNED:-false}"
MY_NAME="${MY_NAME:-}"
TZ="${TZ:-America/Chicago}"
EXPORT_KIND="${EXPORT_KIND:-assignr-csv}"
CANONICALIZE_VENUES="${CANONICALIZE_VENUES:-false}"
DEDUP="${DEDUP:-true}"

if [[ "$ASSIGNMENTS" == "me" && -z "$MY_NAME" ]]; then
  echo "Set MY_NAME when ASSIGNMENTS=me."
  exit 1
fi

MY_NAME_ARGS=()
if [[ -n "$MY_NAME" ]]; then
  MY_NAME_ARGS+=(--my-name="$MY_NAME")
fi

# Strip CRs copied from Windows clipboard
ASSIGNR_CLIENT_ID="$(printf %s "$ASSIGNR_CLIENT_ID" | tr -d '\r')"
ASSIGNR_CLIENT_SECRET="$(printf %s "$ASSIGNR_CLIENT_SECRET" | tr -d '\r')"

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

dotnet run --project src/AssignrImport.fsproj -- \
  --client-id="$ASSIGNR_CLIENT_ID" \
  --client-secret="$ASSIGNR_CLIENT_SECRET" \
  --import="$IMPORT_FILE" \
  --import-kind=arbiter \
  --export-kind="$EXPORT_KIND" \
  --site-id="$SITE_ID" \
  --league="$LEAGUE_NAME" \
  --assignments="$ASSIGNMENTS" \
  --include-unassigned="$INCLUDE_UNASSIGNED" \
  "${MY_NAME_ARGS[@]}" \
  --dedup="$DEDUP" \
  --canonicalize-venues="$CANONICALIZE_VENUES" \
  --tz="$TZ"
