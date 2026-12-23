#!/usr/bin/env bash
set -euo pipefail

# Sauvegarde PostgreSQL Mnemosphere (validation R11)
# Usage: ./scripts/backup-db.sh [fichier_sortie.dump]

DB_HOST="${POSTGRES_HOST:-localhost}"
DB_PORT="${POSTGRES_PORT:-5432}"
DB_NAME="${POSTGRES_DB:-mnemosphere}"
DB_USER="${POSTGRES_USER:-mnemosphere}"
BACKUP_DIR="${BACKUP_DIR:-backups}"
OUT_FILE="${1:-$BACKUP_DIR/mnemosphere-$(date -u +%Y%m%d-%H%M%S).dump}"

mkdir -p "$(dirname "$OUT_FILE")"

echo "Sauvegarde de '$DB_NAME' vers '$OUT_FILE'..."
pg_dump --host="$DB_HOST" --port="$DB_PORT" --username="$DB_USER" \
  --format=custom --no-owner --no-privileges --file="$OUT_FILE" "$DB_NAME"

ls -lh "$OUT_FILE"
echo "Sauvegarde terminée."
