#!/usr/bin/env bash
# Prepares rootless Podman as the container runtime for the tests.
set -euo pipefail

# Stop Docker to prevent tests from silently falling back to it.
sudo systemctl stop docker.socket docker.service

# The runner image includes an outdated Podman version. The homebrew-core commit
# pins Podman and its dependencies. Use a commit that is at least 7 days old.
homebrew_core_commit=47167a2277096026434ba9f20e88e264c682a07a # Podman 6.2.1
eval "$(/home/linuxbrew/.linuxbrew/bin/brew shellenv)"
export HOMEBREW_NO_AUTO_UPDATE=1 HOMEBREW_NO_INSTALL_FROM_API=1
git clone --quiet --depth 1 --revision "$homebrew_core_commit" https://github.com/Homebrew/homebrew-core "$(brew --repository homebrew/core)"
brew install podman

# Use conmon and crun from Homebrew instead of the outdated ones in /usr/bin, and
# allow ping in containers.
mkdir -p "$HOME/.config/containers"
cat > "$HOME/.config/containers/containers.conf" << EOF
[containers]
default_sysctls = ["net.ipv4.ping_group_range=0 0"]

[engine]
conmon_path = ["$HOMEBREW_PREFIX/bin/conmon"]

[engine.runtimes]
crun = ["$HOMEBREW_PREFIX/bin/crun"]
EOF

# Ubuntu 24.04 restricts unprivileged user namespaces, which rootless Podman needs.
# https://github.com/actions/runner-images/issues/10443.
if [ -e /proc/sys/kernel/apparmor_restrict_unprivileged_userns ]; then
  sudo sysctl --write kernel.apparmor_restrict_unprivileged_userns=0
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
