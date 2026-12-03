#!/usr/bin/env bash
# Gera docs/relatorio/RELATORIO.pdf a partir de RELATORIO.md.
# Requer pandoc (>= 3) e Node com o pacote playwright (Chromium).
# Uso: bash docs/relatorio/pdf/build.sh
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
DOC="$(dirname "$HERE")"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

cd "$HERE"
pandoc "$DOC/RELATORIO.md" -f markdown+lists_without_preceding_blankline -t html5 --standalone \
  --shift-heading-level-by=-1 --toc --toc-depth=2 --css style.css --embed-resources \
  --metadata lang=pt -o "$TMP/relatorio.html"

# Coloca o índice depois da capa (subtítulo e nota inicial), antes do capítulo 1.
python3 - "$TMP/relatorio.html" <<'PY'
import re, sys
p = sys.argv[1]
h = open(p, encoding="utf-8").read()
nav = re.search(r'<nav id="TOC".*?</nav>\n', h, re.S).group(0)
h = h.replace(nav, "", 1)
i = h.index('<h1 id="introduction">')
open(p, "w", encoding="utf-8").write(h[:i] + nav + h[i:])
PY

node "$HERE/print.js" "$TMP/relatorio.html" "$DOC/RELATORIO.pdf"
echo "PDF gerado em $DOC/RELATORIO.pdf"
