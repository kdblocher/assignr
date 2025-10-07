set -euo pipefail
: "${ASSIGNR_CLIENT_ID:?ASSIGNR_CLIENT_ID not set}"
: "${ASSIGNR_CLIENT_SECRET:?ASSIGNR_CLIENT_SECRET not set}"

# Strip any CR characters if the vars were copied from a file with CRLF
ASSIGNR_CLIENT_ID="$(printf %s "$ASSIGNR_CLIENT_ID" | tr -d '\r')"
ASSIGNR_CLIENT_SECRET="$(printf %s "$ASSIGNR_CLIENT_SECRET" | tr -d '\r')"

# Run from the project directory to avoid “wrong project” issues
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$SCRIPT_DIR"

dotnet run \
  --client-id="$ASSIGNR_CLIENT_ID" \
  --client-secret="$ASSIGNR_CLIENT_SECRET" \
  --import="../Downloads/gameofficials.csv" \
  --import-kind=gameofficials \
  --export-kind=assignr-csv \
  --site-id=24586 \
  --league="Soccer Planet" \
  --venue="Soccer Planet" \
  --assignments=me \
  --include-unassigned=true \
  --my-name="Kyle Blocher" \
  --tz=America/Chicago