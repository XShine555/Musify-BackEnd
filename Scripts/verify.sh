#!/usr/bin/env bash
# Verification for the BackEnd repository. Run from anywhere: bash scripts/verify.sh
# Local (Windows Git Bash) and CI (Linux) run the same steps. CI sets STANDARDS_DIR to a Standards checkout.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

REPO_NAME="BackEnd"
FAILED_STEPS=()
SKIPPED_STEPS=()

# Converts a path to the form native tools expect (mixed Windows form under Git Bash, unchanged elsewhere).
native_path() {
  if command -v cygpath >/dev/null 2>&1; then
    cygpath -m "$1"
  else
    printf '%s' "$1"
  fi
}

# step "<name>" <command...>: runs the command, records a failure and continues with the next step.
step() {
  local name="$1"
  shift
  echo
  echo "==> $name"
  if "$@"; then
    echo "<== OK: $name"
  else
    echo "<== FAILED: $name"
    FAILED_STEPS+=("$name")
  fi
}

skip() {
  echo
  echo "==> SKIPPED: $1"
  SKIPPED_STEPS+=("$1")
}

# Checks that the shared rules and configuration of this repository are current.
sync_check() {
  local standards=""
  if [ -n "${STANDARDS_DIR:-}" ]; then
    if [ -f "$STANDARDS_DIR/scripts/sync.mjs" ]; then
      standards="$(cd "$STANDARDS_DIR" && pwd)"
    fi
  elif [ -f "$ROOT/../Standards/scripts/sync.mjs" ]; then
    standards="$(cd "$ROOT/../Standards" && pwd)"
  fi

  if [ -z "$standards" ]; then
    echo "No Standards checkout found (STANDARDS_DIR=${STANDARDS_DIR:-unset}, no sibling ../Standards): skipping the sync check."
    return 2
  fi

  if ! command -v node >/dev/null 2>&1; then
    echo "node is not installed: skipping the sync check."
    return 2
  fi

  # sync.mjs resolves repositories as <root>/<Name>. When this checkout has another folder name (CI), link it.
  local workspace
  workspace="$(dirname "$ROOT")"
  if [ "$(basename "$ROOT")" != "$REPO_NAME" ]; then
    workspace="$(mktemp -d)"
    ln -s "$ROOT" "$workspace/$REPO_NAME"
  fi

  node "$(native_path "$standards")/scripts/sync.mjs" --check --repo "$REPO_NAME" --root "$(native_path "$workspace")"
}

run_sync_check() {
  echo
  echo "==> Shared configuration is in sync with Standards"
  local code=0
  sync_check || code=$?
  if [ "$code" -eq 0 ]; then
    echo "<== OK: sync check"
  elif [ "$code" -eq 2 ]; then
    SKIPPED_STEPS+=("sync check")
  else
    echo "<== FAILED: sync check"
    FAILED_STEPS+=("sync check")
  fi
}

finish() {
  echo
  echo "================ verify summary ($REPO_NAME) ================"
  if [ "${#SKIPPED_STEPS[@]}" -gt 0 ]; then
    printf 'skipped: %s\n' "${SKIPPED_STEPS[@]}"
  fi
  if [ "${#FAILED_STEPS[@]}" -gt 0 ]; then
    printf 'FAILED: %s\n' "${FAILED_STEPS[@]}"
    exit 1
  fi
  echo "All steps passed."
}

run_sync_check

# --- Formatting ---
step "dotnet format whitespace" dotnet format whitespace Musify.slnx --verify-no-changes
step "dotnet format style" dotnet format style Musify.slnx --verify-no-changes --severity warn

# --- Build ---
step "build Musify.slnx" dotnet build Musify.slnx

# --- Tests (global.json selects Microsoft.Testing.Platform) ---
# Api.Tests and Infrastructure.Tests use Testcontainers and need a running Docker daemon.
DOCKER_TEST_PROJECTS="Musify.Api.Tests Musify.Infrastructure.Tests"

if command -v docker >/dev/null 2>&1 && docker info >/dev/null 2>&1; then
  step "tests (all projects)" dotnet test --solution Musify.slnx --no-build
else
  echo
  echo "Docker is not available: skipping $DOCKER_TEST_PROJECTS (they use Testcontainers)."
  SKIPPED_STEPS+=("tests of $DOCKER_TEST_PROJECTS")

  for project_dir in Tests/*/; do
    project_name="$(basename "$project_dir")"
    case " $DOCKER_TEST_PROJECTS " in
      *" $project_name "*) continue ;;
    esac

    step "tests $project_name" dotnet test --project "$(ls "$project_dir"*.csproj | head -n 1)" --no-build
  done
fi

finish
