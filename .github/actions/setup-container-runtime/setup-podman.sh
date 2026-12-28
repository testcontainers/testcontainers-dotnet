#!/usr/bin/env bash
# Prepares rootless Podman as the container runtime for the tests.
set -euo pipefail

# Stop Docker to prevent tests from silently falling back to it.
sudo systemctl stop docker.socket docker.service

# The runner image may not include Podman.
if ! command -v podman > /dev/null; then
  sudo apt-get update
  sudo apt-get install --yes podman
fi

# Ubuntu 24.04 restricts unprivileged user namespaces, which rootless Podman needs.
# https://github.com/actions/runner-images/issues/10443.
if [ -e /proc/sys/kernel/apparmor_restrict_unprivileged_userns ]; then
  sudo sysctl --write kernel.apparmor_restrict_unprivileged_userns=0
fi

# The runner image includes MySQL and its AppArmor profile. AppArmor applies it by
# path to mysqld in rootless containers too, and Podman cannot stop them anymore.
mysqld_profile=/etc/apparmor.d/usr.sbin.mysqld
if [ -e "$mysqld_profile" ]; then
  sudo apparmor_parser --remove "$mysqld_profile"
fi

podman_dir="$RUNNER_TEMP/podman"
socket_path="$podman_dir/podman.sock"
mkdir -p "$podman_dir"

# Serve the Docker-compatible API of Podman until the job ends.
nohup podman system service --time=0 "unix://$socket_path" > "$podman_dir/service.log" 2>&1 &

for _ in $(seq 30); do
  if curl --silent --fail --unix-socket "$socket_path" http://localhost/_ping > /dev/null; then
    break
  fi

  sleep 2
done

if ! curl --silent --fail --unix-socket "$socket_path" http://localhost/_ping > /dev/null; then
  echo "::error::The Podman API socket does not answer."
  cat "$podman_dir/service.log"
  exit 1
fi

# Point the Docker CLI and Testcontainers to Podman. Testcontainers mounts this
# socket into Ryuk. A Docker context would not work here, because Testcontainers
# treats a context endpoint like Docker Desktop and mounts /var/run/docker.sock
# into Ryuk instead.
echo "DOCKER_HOST=unix://$socket_path" >> "$GITHUB_ENV"

podman version
