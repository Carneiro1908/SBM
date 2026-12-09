#!/bin/bash
set -euo pipefail

cd /opt/sbm/grocery/deploy
chmod 0600 .env

AR_HOST="${AR_HOST:?Set AR_HOST}"
TOKEN="$(curl -fsS -H 'Metadata-Flavor: Google' \
  'http://metadata.google.internal/computeMetadata/v1/instance/service-accounts/default/token' \
  | python3 -c 'import json,sys; print(json.load(sys.stdin)["access_token"])')"
printf '%s' "$TOKEN" | sudo docker login -u oauth2accesstoken --password-stdin "https://${AR_HOST}"
unset TOKEN

COMPOSE="sudo docker compose"
if ! sudo docker compose version >/dev/null 2>&1; then
  COMPOSE="sudo docker-compose"
fi

$COMPOSE --env-file .env -f docker-compose.yml pull
$COMPOSE --env-file .env -f docker-compose.yml up -d --remove-orphans --wait --wait-timeout 240
$COMPOSE --env-file .env -f docker-compose.yml ps
echo "Grocery API deployment completed successfully."
