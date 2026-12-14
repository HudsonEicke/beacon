#!/usr/bin/env bash
# Deploys one release: back up, check out its tag, pull its images, restart, check health and version.
# Run as root with the release tag, e.g. by the Release workflow through the deploy user's forced SSH command.
set -euo pipefail
umask 022

CONFIG=/etc/beacon/deploy.env
# shellcheck source-path=SCRIPTDIR source=deploy.env.example
source "$CONFIG"

: "${BEACON_DIR:?BEACON_DIR is not set in $CONFIG}"
: "${BEACON_USER:?BEACON_USER is not set in $CONFIG}"
: "${HEALTH_URL:?HEALTH_URL is not set in $CONFIG}"
BACKUP_SERVICE="${BACKUP_SERVICE-beacon-backup.service}"

tag="${1:-}"
if [[ ! "$tag" =~ ^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$ ]]; then
    echo "usage: beacon-deploy <release tag, e.g. v1.2.3>" >&2
    exit 2
fi
version="${tag#v}"

exec 9> /run/lock/beacon-deploy.lock
if ! flock -n 9; then
    echo "Another deploy is already running." >&2
    exit 1
fi

# -H so git reads the owner's config, not root's
as_owner() {
    sudo -u "$BEACON_USER" -H -- "$@"
}

compose() {
    docker compose -f "$BEACON_DIR/compose.yaml" --env-file "$BEACON_DIR/.env" --env-file "$BEACON_DIR/release.env" "$@"
}

echo "==> Fetching main and release tags"
as_owner git -C "$BEACON_DIR" fetch --quiet --tags origin main
if ! as_owner git -C "$BEACON_DIR" rev-parse --quiet --verify "refs/tags/$tag^{commit}" > /dev/null; then
    echo "There is no release tag $tag." >&2
    exit 1
fi
if ! as_owner git -C "$BEACON_DIR" merge-base --is-ancestor "$tag" origin/main; then
    echo "$tag is not on main, refusing to deploy it." >&2
    exit 1
fi

if [[ -n "$BACKUP_SERVICE" ]]; then
    echo "==> Backing up the database"
    systemctl start "$BACKUP_SERVICE"
fi

echo "==> Checking out $tag"
as_owner git -C "$BEACON_DIR" checkout --quiet --detach "$tag"
printf 'BEACON_VERSION=%s\n' "$version" > "$BEACON_DIR/release.env"
chown "$BEACON_USER:" "$BEACON_DIR/release.env"

echo "==> Pulling images"
compose pull --quiet api web

echo "==> Starting"
compose up -d --no-build

echo "==> Waiting for $HEALTH_URL"
healthy=false
for _ in $(seq 1 30); do
    # --connect-to sends the request to this server whatever DNS says, but still checks the real certificate
    if curl -fs -m 5 --connect-to ::127.0.0.1: -o /dev/null "$HEALTH_URL"; then
        healthy=true
        break
    fi
    sleep 2
done

if [[ "$healthy" != true ]]; then
    echo "Health check failed. The new version is still running; check 'docker compose logs api' on the server." >&2
    exit 1
fi

echo "==> Checking the running version"
version_url="${HEALTH_URL%/health}/version"
running="$(curl -fsS -m 5 --connect-to ::127.0.0.1: "$version_url" | sed -n 's/.*"version":"\([^"]*\)".*/\1/p' || true)"
if [[ "$running" != "$version" ]]; then
    echo "The API reports version '$running', not $version, so the new image isn't the one running." >&2
    exit 1
fi

echo "==> Removing images unused for a week"
docker image prune -af --filter "until=168h" > /dev/null

echo "==> Deployed $tag"
