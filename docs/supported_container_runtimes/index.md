# Supported container runtimes

Testcontainers connects to any runtime that serves the Docker Engine API. This page lists runtimes other than Docker and the settings they need.

## Kiri

[Kiri](https://runkiri.com) is an open-source container runtime that serves the Docker Engine API. On macOS, Kiri listens on `~/.kiri/run/docker.sock`. To run your tests against Kiri, set `DOCKER_HOST` to that socket:

```shell
export DOCKER_HOST=unix://${HOME}/.kiri/run/docker.sock
```
