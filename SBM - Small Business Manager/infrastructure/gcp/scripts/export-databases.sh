#!/bin/bash
set -euo pipefail

# ==============================================================================
# SBM Database Export Script
# Creates consistent, compressed dumps of PostgreSQL databases (auth, bakery & restaurant)
# directly from the running Docker containers, along with volume tarballs.
# ==============================================================================

BACKUP_DIR="${BACKUP_DIR:-/opt/sbm/backups}"
TIMESTAMP="$(date +%Y%m%d_%H%M%S)"
TARGET_DIR="${BACKUP_DIR}/${TIMESTAMP}"

mkdir -p "${TARGET_DIR}"
chmod 0700 "${TARGET_DIR}"

echo "==> Starting database export at ${TIMESTAMP} to ${TARGET_DIR}..."

# Source the deployed environment (with the former root location as a fallback).
ENV_FILE="/opt/sbm/deploy/.env"
if [ ! -f "$ENV_FILE" ]; then ENV_FILE="/opt/sbm/.env"; fi
if [ -f "$ENV_FILE" ]; then
  # shellcheck disable=SC1091
  set -a
  source "$ENV_FILE"
  set +a
fi

AUTH_USER="${AUTH_DB_USER:-sbm_auth_user}"
BAKERY_USER="${BAKERY_DB_USER:-sbm_bakery_user}"
RESTAURANT_USER="${RESTAURANT_DB_USER:-sbm_restaurant_user}"

echo "--> 1. Dumping sbm_auth database (custom format)..."
docker exec sbm-auth-db pg_dump -U "${AUTH_USER}" -d sbm_auth -Fc -f "/tmp/sbm_auth_${TIMESTAMP}.dump"
docker cp "sbm-auth-db:/tmp/sbm_auth_${TIMESTAMP}.dump" "${TARGET_DIR}/sbm_auth.dump"
docker exec sbm-auth-db rm -f "/tmp/sbm_auth_${TIMESTAMP}.dump"

echo "--> 2. Dumping sbm_bakery database (custom format)..."
docker exec sbm-bakery-db pg_dump -U "${BAKERY_USER}" -d sbm_bakery -Fc -f "/tmp/sbm_bakery_${TIMESTAMP}.dump"
docker cp "sbm-bakery-db:/tmp/sbm_bakery_${TIMESTAMP}.dump" "${TARGET_DIR}/sbm_bakery.dump"
docker exec sbm-bakery-db rm -f "/tmp/sbm_bakery_${TIMESTAMP}.dump"

echo "--> 3. Dumping sbm_restaurant database (custom format)..."
docker exec sbm-restaurant-db pg_dump -U "${RESTAURANT_USER}" -d sbm_restaurant -Fc -f "/tmp/sbm_restaurant_${TIMESTAMP}.dump"
docker cp "sbm-restaurant-db:/tmp/sbm_restaurant_${TIMESTAMP}.dump" "${TARGET_DIR}/sbm_restaurant.dump"
docker exec sbm-restaurant-db rm -f "/tmp/sbm_restaurant_${TIMESTAMP}.dump"

echo "--> 4. Exporting raw Docker volume data (auth, bakery & restaurant)..."
# Temporary container mounts the volume and exports an archive
docker run --rm \
  -v auth-db-data:/source:ro \
  -v "${TARGET_DIR}":/backup \
  alpine tar -czf "/backup/auth-db-data-volume.tar.gz" -C /source .

docker run --rm \
  -v bakery-db-data:/source:ro \
  -v "${TARGET_DIR}":/backup \
  alpine tar -czf "/backup/bakery-db-data-volume.tar.gz" -C /source .

docker run --rm \
  -v restaurant-db-data:/source:ro \
  -v "${TARGET_DIR}":/backup \
  alpine tar -czf "/backup/restaurant-db-data-volume.tar.gz" -C /source .

echo "--> 5. Generating SHA256 checksums..."
(
  cd "${TARGET_DIR}"
  sha256sum sbm_auth.dump sbm_bakery.dump sbm_restaurant.dump auth-db-data-volume.tar.gz bakery-db-data-volume.tar.gz restaurant-db-data-volume.tar.gz > SHA256SUMS
)

echo "==> Database export completed successfully!"
echo "Files created in ${TARGET_DIR}:"
ls -lh "${TARGET_DIR}"
