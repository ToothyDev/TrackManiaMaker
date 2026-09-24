#!/usr/bin/env bash
# SessionStart hook: make sure the .NET 10 SDK is available in cloud sessions
# (decision 18). Does nothing if a .NET 10 SDK is already installed. Local sessions
# are left alone.
#
# Install source: Ubuntu's own `dotnet-sdk-10.0` package (the cloud container is
# Ubuntu 24.04). Microsoft's download host (builds.dotnet.microsoft.com, used by
# dotnet-install.sh) is blocked by the container's network policy (decision 26).
set -euo pipefail

if [ "${CLAUDE_CODE_REMOTE:-}" != "true" ]; then
  exit 0
fi

if [ -n "${CLAUDE_ENV_FILE:-}" ]; then
  {
    echo "export DOTNET_CLI_TELEMETRY_OPTOUT=1"
    echo "export DOTNET_NOLOGO=1"
  } >> "$CLAUDE_ENV_FILE"
fi

if command -v dotnet >/dev/null 2>&1 && dotnet --list-sdks 2>/dev/null | grep -q '^10\.'; then
  exit 0
fi

echo "Installing .NET 10 SDK (apt: dotnet-sdk-10.0) ..." >&2
SUDO=""
if [ "$(id -u)" -ne 0 ]; then SUDO="sudo"; fi
# Some preconfigured third-party apt sources may be unreachable; ignore their errors.
$SUDO apt-get update -qq >&2 || true
DEBIAN_FRONTEND=noninteractive $SUDO apt-get install -y -qq dotnet-sdk-10.0 >&2
dotnet --version >&2
