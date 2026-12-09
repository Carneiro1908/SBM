#!/bin/bash
set -euo pipefail

export DEBIAN_FRONTEND=noninteractive

apt-get update
apt-get upgrade -y
apt-get install -y ca-certificates curl gnupg lsb-release docker.io docker-compose-v2 unattended-upgrades e2fsprogs

DATA_DEVICE=/dev/disk/by-id/google-sbm-grocery-data
DATA_MOUNT=/mnt/sbm-grocery-data
install -d -m 0750 "$DATA_MOUNT"
for attempt in $(seq 1 30); do
  [[ -b "$DATA_DEVICE" ]] && break
  sleep 2
done
if [[ ! -b "$DATA_DEVICE" ]]; then
  echo "Dedicated grocery data disk was not attached." >&2
  exit 1
fi

if ! blkid "$DATA_DEVICE" >/dev/null 2>&1; then
  mkfs.ext4 -F "$DATA_DEVICE"
fi
DATA_UUID="$(blkid -s UUID -o value "$DATA_DEVICE")"
if ! grep -q "$DATA_UUID" /etc/fstab; then
  echo "UUID=$DATA_UUID $DATA_MOUNT ext4 defaults,nofail 0 2" >> /etc/fstab
fi
mount "$DATA_MOUNT" || mount -a

install -d -m 0750 -o ubuntu -g ubuntu /opt/sbm/grocery/deploy
install -d -m 0750 "$DATA_MOUNT/postgres" "$DATA_MOUNT/protection-keys"
ln -sfn "$DATA_MOUNT" /opt/sbm/grocery/data

install -d -m 0755 /etc/docker
cat > /etc/docker/daemon.json <<'EOF'
{
  "log-driver": "json-file",
  "log-opts": {"max-size": "10m", "max-file": "5"},
  "live-restore": true
}
EOF

usermod -aG docker ubuntu || true
systemctl enable --now docker
systemctl restart docker
systemctl enable --now apt-daily.timer apt-daily-upgrade.timer

echo "SBM grocery server bootstrap completed successfully."
