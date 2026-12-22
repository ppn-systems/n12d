#!/usr/bin/env bash
# Says what a run has to do, from the files that changed: "code" to build and test, "site" to deploy.
# Without a commit to compare with, everything counts as changed.
#
#   changes.sh [base]    prints code=true|false and site=true|false
set -euo pipefail

base="${1:-}"
code=false
site=false

if [[ -z "$base" ]] || ! git merge-base --is-ancestor "$base" HEAD 2> /dev/null; then
  echo "No earlier commit to compare with." >&2
  code=true
  site=true
else
  while IFS= read -r file; do
    case "$file" in
      *.md) ;;
      src/* | library/*.dll | Directory.*.props | Version.props | global.json | nuget.config)
        code=true
        site=true
        ;;
      tests/* | library/* | .github/workflows/ci.yml | .github/scripts/*)
        code=true
        ;;
    esac
  done < <(git -c core.quotePath=false diff --name-only --no-renames "$base" HEAD)
fi

echo "code=$code"
echo "site=$site"
