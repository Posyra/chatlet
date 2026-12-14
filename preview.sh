#!/usr/bin/env sh
# The renderer only sees the isolated Everywhere profile and synthetic content.
set -eu
cd "$(dirname "$0")"
case "${1:-}" in
    --english|'') ;;
    *) echo 'Usage: ./preview.sh [--english]' >&2; exit 2 ;;
esac
./proof.sh --walkthrough "$@"
python3 -m build.preview "$@"
