#!/usr/bin/env bash
set -euo pipefail

: "${AR_HOST:?AR_HOST is required}"

echo "Extracting release bundle to /opt/sbm/deploy..."
sudo mkdir -p /opt/sbm/deploy
sudo tar -xzf /tmp/sbm-deploy.tar.gz -C /opt/sbm/deploy
rm -f /tmp/sbm-deploy.tar.gz

echo "Authenticating Docker with Artifact Registry..."
AR_TOKEN="$(curl --fail --silent --show-error \
  -H 'Metadata-Flavor: Google' \
  'http://metadata.google.internal/computeMetadata/v1/instance/service-accounts/default/token' \
  | python3 -c 'import json,sys; print(json.load(sys.stdin)["access_token"])')"
printf '%s' "$AR_TOKEN" | sudo docker login -u oauth2accesstoken --password-stdin "$AR_HOST"
unset AR_TOKEN

cd /opt/sbm/deploy

COMPOSE="docker compose"
if ! sudo docker compose version >/dev/null 2>&1; then
  if sudo docker-compose version >/dev/null 2>&1; then
    COMPOSE="docker-compose"
  fi
fi

echo "Pulling updated container images using $COMPOSE..."
sudo $COMPOSE --env-file /opt/sbm/deploy/.env -f docker-compose.yml pull

echo "Starting services..."
sudo $COMPOSE --env-file /opt/sbm/deploy/.env -f docker-compose.yml up -d --remove-orphans --wait --wait-timeout 240

echo "Pruning dangling images..."
sudo docker image prune --force --filter until=168h || true

echo "Remote deployment completed successfully."
