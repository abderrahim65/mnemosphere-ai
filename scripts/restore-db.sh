#!/usr/bin/env bash
set -euo pipefail

# Restauration PostgreSQL Mnemosphere (validation R11)
# Usage: ./scripts/restore-db.sh backups/mnemosphere-YYYYMMDD-HHMMSS.dump

if [ "$#" -lt 1 ]; then
  echo "Usage: $0 <fichier_sauvegarde.dump>" >&2
  exit 1
fi

DUMP_FILE="$1"
if [ ! -f "$DUMP_FILE" ]; then
  echo "Erreur: fichier introuvable : $DUMP_FILE" >&2
  exit 1
fi

DB_HOST="${POSTGRES_HOST:-localhost}"
DB_PORT="${POSTGRES_PORT:-5432}"
DB_NAME="${POSTGRES_DB:-mnemosphere}"
DB_USER="${POSTGRES_USER:-mnemosphere}"

echo "Restauration de '$DUMP_FILE' dans '$DB_NAME'..."
pg_restore --host="$DB_HOST" --port="$DB_PORT" --username="$DB_USER" \
  --dbname="$DB_NAME" --clean --if-exists --no-owner --no-privileges "$DUMP_FILE"

echo "Restauration terminée. Vérifiez les comptes et musées via GET /api/museums/public."
