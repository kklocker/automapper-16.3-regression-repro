#!/usr/bin/env bash
# Usage: ./run.sh [mode] [runs] [mode args...]   e.g. ./run.sh multi 4 128 16
# Builds the repro against both AutoMapper versions, runs each in a fresh process (alternating, one at a time)
# and prints median [min-max] per metric. Requires the .NET 10 SDK and python3.
set -euo pipefail
cd "$(dirname "$0")"

MODE="${1:-cold}"
RUNS="${2:-7}"
shift $(($# > 2 ? 2 : $#))
EXTRA=("$@")
VERSIONS=(16.2.0 16.3.0)

for v in "${VERSIONS[@]}"; do
    echo "Building against AutoMapper $v..." >&2
    log="$(dotnet build src/AmRepro/AmRepro.csproj -c Release -p:AmVersion="$v" -o "out/$v" --nologo -v q 2>&1)" || {
        echo "$log"
        exit 1
    }
done

OUT="$(mktemp -d)"
trap 'rm -rf "$OUT"' EXIT
for ((i = 1; i <= RUNS; i++)); do
    for v in "${VERSIONS[@]}"; do
        echo "Run $i/$RUNS, $v" >&2
        # ${EXTRA[@]+...} keeps bash 3.2 (macOS) happy under set -u when there are no mode args
        dotnet "out/$v/AmRepro.dll" "$MODE" ${EXTRA[@]+"${EXTRA[@]}"} | tail -n 1 >>"$OUT/$v.jsonl"
    done
done

python3 - "$OUT" "${VERSIONS[@]}" <<'PY'
import json
import sys

out, versions = sys.argv[1], sys.argv[2:]
data = {v: [json.loads(line) for line in open(f"{out}/{v}.jsonl")] for v in versions}


def summary(values):
    s = sorted(values)
    return f"{s[(len(s) - 1) // 2]:g} [{s[0]:g}-{s[-1]:g}]"


metrics = [k for k in data[versions[0]][0] if not k.startswith(("amVersion", "amInformational"))]
print(f"{'metric':42} " + " ".join(f"{v:28}" for v in versions))
for k in metrics:
    print(f"{k:42} " + " ".join(f"{summary([float(r[k]) for r in data[v]]):28}" for v in versions))
PY
