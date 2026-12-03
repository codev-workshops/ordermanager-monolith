#!/usr/bin/env bash
# Smoke-tests a built OrderManager image: starts it, waits for readiness and
# checks the SPA, the SPA fallback, Swagger and the seeded API endpoints.
# Usage: scripts/smoke-test.sh <image> [host-port]
set -euo pipefail

IMAGE="${1:?usage: $0 <image> [host-port]}"
PORT="${2:-18080}"
NAME="ordermanager-smoke-$$"
BASE="http://localhost:${PORT}"
failures=0

cleanup() {
  if [[ $failures -ne 0 ]]; then
    echo "--- container logs ---"
    docker logs "$NAME" 2>&1 | tail -n 100 || true
  fi
  docker rm -f "$NAME" >/dev/null 2>&1 || true
}
trap cleanup EXIT

docker run -d --name "$NAME" -p "${PORT}:8080" "$IMAGE" >/dev/null

for _ in $(seq 1 60); do
  if curl -fs -o /dev/null "$BASE/api/products"; then break; fi
  if [[ "$(docker inspect -f '{{.State.Running}}' "$NAME")" != "true" ]]; then
    echo "::error::container exited before becoming ready"; failures=1; exit 1
  fi
  sleep 1
done

check() {
  local path="$1" expect="$2" body
  if ! body="$(curl -fsS "$BASE$path")"; then
    echo "FAIL $path: request failed"; failures=$((failures + 1)); return
  fi
  case "$expect" in
    html)
      grep -q '<app-root' <<<"$body" || { echo "FAIL $path: no <app-root>"; failures=$((failures + 1)); return; } ;;
    nonempty-array)
      [[ "$(jq 'if type == "array" then length else -1 end' <<<"$body")" -gt 0 ]] \
        || { echo "FAIL $path: expected a non-empty JSON array"; failures=$((failures + 1)); return; } ;;
    array)
      [[ "$(jq 'type' <<<"$body")" == '"array"' ]] \
        || { echo "FAIL $path: expected a JSON array"; failures=$((failures + 1)); return; } ;;
    openapi)
      jq -e '.openapi and .paths["/api/Orders"]' <<<"$body" >/dev/null \
        || { echo "FAIL $path: not an OpenAPI document with /api/Orders"; failures=$((failures + 1)); return; } ;;
  esac
  echo "ok   $path"
}

check /                          html
check /orders                    html
check /swagger/v1/swagger.json   openapi
check /api/products              nonempty-array
check /api/customers             nonempty-array
check /api/inventory             nonempty-array
check /api/orders                array
check /api/inventory/low-stock   array

if [[ $failures -ne 0 ]]; then
  echo "::error::smoke tests failed: $failures check(s)"
  exit 1
fi
echo "smoke tests passed"
