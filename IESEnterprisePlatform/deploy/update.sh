#!/usr/bin/env bash
# Controlled client update: pull pinned images and recreate containers.
# Usage:
#   IES_VERSION=v1.4.2 ./update.sh
#   ./update.sh v1.4.2
set -euo pipefail

cd "$(dirname "$0")"

if [[ -n "${1:-}" ]]; then
  export IES_VERSION="$1"
fi

if [[ -z "${IES_VERSION:-}" ]]; then
  echo "ERROR: IES_VERSION is not set. Example: IES_VERSION=v1.4.2 ./update.sh" >&2
  exit 1
fi

if [[ ! -f .env ]]; then
  echo "ERROR: .env not found. Copy .env.example to .env and configure it." >&2
  exit 1
fi

# shellcheck disable=SC1091
set -a
source .env
set +a
export IES_VERSION

echo "==> Updating IES Enterprise to ${IES_VERSION}"
echo "==> Pulling images..."
docker compose pull api web migrator

echo "==> Recreating services (migrator + api + web)..."
docker compose up -d migrator api web proxy

echo "==> Status:"
docker compose ps

echo "Done. App version: ${IES_VERSION}"
echo "Note: MigrationRunner is a long-running worker; schema changes for new"
echo "      tenants are applied by that worker when provisioning runs."
