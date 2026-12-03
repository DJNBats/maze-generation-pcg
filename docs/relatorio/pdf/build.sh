#!/usr/bin/env bash
# Gera docs/relatorio/RELATORIO.pdf a partir de RELATORIO.md (ver build.py).
set -euo pipefail
python3 "$(cd "$(dirname "$0")" && pwd)/build.py"
