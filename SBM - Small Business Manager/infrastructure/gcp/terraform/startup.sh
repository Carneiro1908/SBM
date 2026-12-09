#!/bin/bash
set -euo pipefail

export DEBIAN_FRONTEND=noninteractive

apt-get update
apt-get upgrade -y
apt-get install -y ca-certificates curl gnupg lsb-release docker.io docker-compose-v2 unattended-upgrades

# Ensure /opt/sbm directories exist with appropriate permissions
install -d -m 0750 -o ubuntu -g ubuntu /opt/sbm/deploy
install -d -m 0750 -o ubuntu -g ubuntu /opt/sbm/backups
install -d -m 0750 -o ubuntu -g ubuntu /opt/sbm/scripts

# Configure Docker logging & live-restore
install -d -m 0755 /etc/docker
cat > /etc/docker/daemon.json <<'EOF'
{
  "log-driver": "json-file",
  "log-opts": {
    "max-size": "10m",
    "max-file": "5"
  },
  "live-restore": true
}
EOF

# Grant ubuntu user docker access
usermod -aG docker ubuntu || true

systemctl enable --now docker
systemctl restart docker
systemctl enable --now apt-daily.timer apt-daily-upgrade.timer

echo "SBM GCP node bootstrap completed successfully."
