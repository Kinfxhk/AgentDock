#!/usr/bin/env bash
set -euo pipefail

# Generic open-source privacy & secret audit.
# Contains zero hardcoded personal identifiers and scans the entire working tree (including itself).
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
echo "Running generic privacy & secret audit on: $ROOT"

# Build regexes without embedding literal triggers that match this script itself
HOME_PATH_RE='/''Users/[A-Za-z0-9._-]+/'
WIN_HOME_PATH_RE='C:\\''Users\\[A-Za-z0-9._-]+\\'
SECRET_RE='(gh''p_[A-Za-z0-9]{20,}|gh''o_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|sk-[A-Za-z0-9]{20,}|AKIA[0-9A-Z]{16}|BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY)'
PRIVATE_IP_RE='(100\.(6[4-9]|[7-9][0-9]|1[0-1][0-9]|12[0-7])\.[0-9]+\.[0-9]+|192\.168\.[0-9]+\.[0-9]+|10\.[0-9]+\.[0-9]+\.[0-9]+)'

FAIL=0

check_pattern() {
  local label="$1"
  local pattern="$2"
  local hits
  hits="$(grep -rnE "$pattern" "$ROOT" \
    --exclude-dir=build \
    --exclude-dir=DerivedData \
    --exclude-dir=bin \
    --exclude-dir=obj \
    --exclude-dir=publish \
    --exclude-dir=.git \
    --exclude-dir=AgentDock.xcodeproj \
    --exclude-dir=Assets.xcassets \
    --exclude='*.png' \
    --exclude='*.icns' \
    --exclude='*.ico' || true)"
  if [[ -n "$hits" ]]; then
    echo "FAIL [$label]:"
    echo "$hits"
    FAIL=1
  fi
}

check_pattern "Absolute macOS Home Path" "$HOME_PATH_RE"
check_pattern "Absolute Windows Home Path" "$WIN_HOME_PATH_RE"
check_pattern "Secret / Token / Private Key" "$SECRET_RE"
check_pattern "Private / Tailnet IP Address" "$PRIVATE_IP_RE"

if [[ "$FAIL" -ne 0 ]]; then
  echo "Privacy audit FAILED."
  exit 1
fi

echo "PASS: Generic privacy & secret audit clean."
