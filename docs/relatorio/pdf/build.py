"""
Gera docs/relatorio/RELATORIO.pdf a partir de docs/relatorio/RELATORIO.md, em formato académico.

Passos:
  1. pandoc: Markdown -> HTML (template com capa, estilo, equações em MathML, imagens embutidas);
  2. pós-processamento: numeração de figuras, tabelas e equações, referências cruzadas (@fig:, @tbl:, @eq:),
     índice, lista de figuras e lista de tabelas;
  3. Chromium (Playwright) imprime o HTML em PDF; os números de página do índice e das listas são obtidos do próprio
     PDF e o documento é impresso de novo até estabilizarem;
  4. numeração das páginas: capa sem número, páginas pré-textuais em romano, corpo do texto em árabe a partir da
     Introdução.

Requer: pandoc >= 3, Node com o pacote playwright, poppler (pdftotext), Python com beautifulsoup4, pypdf e reportlab.
Uso: python3 docs/relatorio/pdf/build.py
"""
import copy
import io
import re
import subprocess
import sys
import tempfile
import unicodedata
from pathlib import Path

from bs4 import BeautifulSoup, Comment, NavigableString
from pypdf import PdfReader, PdfWriter
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.pdfgen import canvas

HERE = Path(__file__).resolve().parent
DOC = HERE.parent
SRC = DOC / "RELATORIO.md"
OUT = DOC / "RELATORIO.pdf"
FONT = "/usr/share/fonts/truetype/liberation/LiberationSerif-Regular.ttf"
DASH = "–"


def run(cmd, **kw):
    subprocess.run(cmd, check=True, **kw)


# ---------------------------------------------------------------- 1. pandoc
def pandoc(html_path):
    run(["pandoc", str(SRC), "-f", "markdown-citations+lists_without_preceding_blankline", "-t", "html5",
         "--standalone", "--template", str(HERE / "template.html"), "--css", str(HERE / "style.css"),
         "--embed-resources", "--mathml", "--resource-path", str(DOC), "-o", str(html_path)])


# ---------------------------------------------------------------- 2. pós-processamento
ID_RE = re.compile(r"\s*\{#((?:tbl|eq|fig):[\w-]+)\}\s*$")
REF_RE = re.compile(r"@(fig|tbl|eq):([\w-]+)")
HEAD_RE = re.compile(r"^(\d+(?:\.\d+)*)\.?\s+(.*)$", re.S)


def strip_trailing_id(tag):
    """Remove '{#tbl:x}' do fim do texto de um elemento e devolve o identificador."""
    for node in reversed(list(tag.descendants)):
        if isinstance(node, NavigableString) and node.strip():
            m = ID_RE.search(node)
            if m:
                node.replace_with(node[: m.start()])
                return m.group(1)
            return None
    return None


def plain(tag):
    """Texto de um elemento com os espaços normalizados (sem espaços extra à volta de <em>, <code>, …)."""
    return re.sub(r"\s+", " ", tag.get_text()).strip()


def rich(tag):
    """Cópia do conteúdo de um elemento (mantém itálicos e código no índice e nas listas)."""
    return [copy.copy(c) for c in tag.contents]


NUM_RE = re.compile(r"^\s*\d+(?:\.\d+)*\.?\s+")


def postprocess(html):
    soup = BeautifulSoup(html, "html.parser")
    refs = {}
    figures, tables = [], []

    # tabelas
    for table in soup.find_all("table"):
        prev = table.find_previous(["h1", "h2", "h3"])
        if prev is not None and "siglas" in (prev.get("class") or []):
            table["class"] = table.get("class", []) + ["tabela-siglas"]
            if table.caption:
                table.caption.decompose()
            continue
        cap = table.caption
        if cap is None:
            continue
        n = len(tables) + 1
        tid = strip_trailing_id(cap) or f"tbl:auto-{n}"
        table["id"] = tid
        texto = rich(cap)
        cap.insert(0, NavigableString(f" {DASH} "))
        lab = soup.new_tag("span", attrs={"class": "rotulo"})
        lab.string = f"Tabela {n}"
        cap.insert(0, lab)
        refs[tid] = f"Tabela {n}"
        tables.append((tid, n, texto))

    # figuras
    for fig in soup.find_all("figure"):
        cap = fig.figcaption
        n = len(figures) + 1
        fid = fig.get("id") or f"fig:auto-{n}"
        fig["id"] = fid
        if cap is None:
            continue
        del cap["aria-hidden"]
        texto = rich(cap)
        cap.insert(0, NavigableString(f" {DASH} "))
        lab = soup.new_tag("span", attrs={"class": "rotulo"})
        lab.string = f"Figura {n}"
        cap.insert(0, lab)
        refs[fid] = f"Figura {n}"
        figures.append((fid, n, texto))

    # equações: <p><math display=block>…</math> {#eq:x}</p>
    neq = 0
    for p in soup.find_all("p"):
        math = p.find("math", attrs={"display": "block"})
        if math is None:
            continue
        eid = strip_trailing_id(p)
        neq += 1
        eid = eid or f"eq:auto-{neq}"
        div = soup.new_tag("div", attrs={"class": "equacao", "id": eid})
        corpo = soup.new_tag("div", attrs={"class": "eq-corpo"})
        corpo.append(math.extract())
        num = soup.new_tag("div", attrs={"class": "eq-num"})
        num.string = f"({neq})"
        div.append(corpo)
        div.append(num)
        p.replace_with(div)
        refs[eid] = f"Equação ({neq})"

    # referências cruzadas no texto
    for node in list(soup.find_all(string=REF_RE)):
        if isinstance(node, Comment) or node.find_parent(["code", "pre", "script", "style", "math"]):
            continue
        parts, last = [], 0
        for m in REF_RE.finditer(node):
            key = f"{m.group(1)}:{m.group(2)}"
            if key not in refs:
                sys.exit(f"Referência desconhecida: @{key}")
            parts.append(NavigableString(node[last:m.start()]))
            a = soup.new_tag("a", href=f"#{key}")
            a.string = refs[key]
            parts.append(a)
            last = m.end()
        parts.append(NavigableString(node[last:]))
        for part in parts:
            node.insert_before(part)
        node.extract()

    # índice e listas
    headings = []
    for h in soup.find_all(["h1", "h2"]):
        cls = h.get("class") or []
        if "pre" in cls or "capa-titulo" in cls:
            continue
        headings.append(h)

    def entrada(nivel, num, conteudo, ref):
        div = soup.new_tag("div", attrs={"class": f"entrada {nivel}"})
        txt = soup.new_tag("span", attrs={"class": "txt"})
        if num:
            s = soup.new_tag("span", attrs={"class": "num"})
            s.string = num
            txt.append(s)
        a = soup.new_tag("a", href=f"#{ref}")
        for node in conteudo:
            a.append(NavigableString(node) if isinstance(node, str) and not isinstance(node, NavigableString) else node)
        txt.append(a)
        div.append(txt)
        div.append(soup.new_tag("span", attrs={"class": "pontos"}))
        pg = soup.new_tag("span", attrs={"class": "pg", "data-ref": ref})
        pg.string = "00"
        div.append(pg)
        return div

    def secao(classe, titulo, ident):
        sec = soup.new_tag("section", attrs={"class": f"indice {classe}"})
        h = soup.new_tag("h1", attrs={"class": "pre", "id": ident})
        h.string = titulo
        sec.append(h)
        return sec

    toc = secao("lista-indice", "Índice", "indice")
    for h in headings:
        m = HEAD_RE.match(plain(h))
        num = m.group(1) + ("." if h.name == "h1" else "") if m else ""
        conteudo = rich(h)
        if num and conteudo and isinstance(conteudo[0], NavigableString):
            conteudo[0] = NavigableString(NUM_RE.sub("", str(conteudo[0]), count=1))
        toc.append(entrada("n1" if h.name == "h1" else "n2", num, conteudo, h["id"]))

    lof = secao("lista lista-figuras", "Lista de figuras", "lista-de-figuras")
    for fid, n, texto in figures:
        lof.append(entrada("nf", "", [f"Figura {n} {DASH} "] + texto, fid))
    lot = secao("lista lista-tabelas", "Lista de tabelas", "lista-de-tabelas")
    for tid, n, texto in tables:
        lot.append(entrada("nt", "", [f"Tabela {n} {DASH} "] + texto, tid))

    siglas = soup.find("h1", class_="siglas")
    for sec in (toc, lof, lot):
        siglas.insert_before(sec)

    targets = [(h["id"], plain(h)) for h in headings]
    targets += [(fid, f"Figura {n} {DASH}") for fid, n, _ in figures]
    targets += [(tid, f"Tabela {n} {DASH}") for tid, n, _ in tables]
    return soup, targets


# ---------------------------------------------------------------- 3. impressão e paginação
def print_pdf(html_path, pdf_path):
    run(["node", str(HERE / "print.js"), str(html_path), str(pdf_path)])


def norm(s):
    s = unicodedata.normalize("NFC", s).replace("­", "")
    return re.sub(r"\s+", " ", s).strip()


def page_texts(pdf_path):
    out = subprocess.run(["pdftotext", "-enc", "UTF-8", str(pdf_path), "-"], check=True, capture_output=True).stdout
    return [norm(t) for t in out.decode("utf-8").split("\f")]


def locate(pages, headings, captions):
    """Página (índice 0) de início do corpo e página de cada alvo."""
    first = norm(headings[0][1])
    body = next(i for i, t in enumerate(pages) if t.startswith(first))
    found, cur = {}, body
    for ref, text in headings:
        t = norm(text)
        i = next((k for k in range(cur, len(pages)) if t in pages[k]), None)
        if i is None:
            sys.exit(f"Título não encontrado no PDF: {text}")
        found[ref] = i
        cur = i
    for ref, text in captions:
        t = norm(text)
        i = next((k for k in range(body, len(pages)) if t in pages[k]), None)
        if i is None:
            sys.exit(f"Legenda não encontrada no PDF: {text}")
        found[ref] = i
    return body, found


def roman(n):
    vals = [(10, "x"), (9, "ix"), (5, "v"), (4, "iv"), (1, "i")]
    s = ""
    for v, r in vals:
        while n >= v:
            s += r
            n -= v
    return s


def stamp(pdf_in, pdf_out, body, title, authors):
    pdfmetrics.registerFont(TTFont("Serif", FONT))
    reader = PdfReader(str(pdf_in))
    writer = PdfWriter(clone_from=reader)
    for i, page in enumerate(writer.pages):
        if i == 0:
            continue
        label = roman(i + 1) if i < body else str(i - body + 1)
        w, h = float(page.mediabox.width), float(page.mediabox.height)
        buf = io.BytesIO()
        c = canvas.Canvas(buf, pagesize=(w, h))
        c.setFont("Serif", 11)
        # canto inferior direito, alinhado com a margem direita (20 mm)
        c.drawRightString(w - 20 * 72 / 25.4, 13 * 72 / 25.4, label)
        c.save()
        buf.seek(0)
        page.merge_page(PdfReader(buf).pages[0])
    writer.add_metadata({"/Title": title, "/Author": authors, "/Subject": "Inteligência Artificial para Jogos",
                         "/Keywords": "geração procedimental de conteúdo; labirintos; algoritmos genéticos; pesquisa"})
    # rótulos de página no leitor de PDF iguais aos impressos (i, ii, … e 1, 2, …)
    writer.set_page_label(0, body - 1, style="/r", start=1)
    writer.set_page_label(body, len(writer.pages) - 1, style="/D", start=1)
    with open(pdf_out, "wb") as f:
        writer.write(f)


def main():
    with tempfile.TemporaryDirectory() as tmp:
        tmp = Path(tmp)
        html_path, pdf_path = tmp / "relatorio.html", tmp / "relatorio.pdf"
        pandoc(html_path)
        soup, targets = postprocess(html_path.read_text(encoding="utf-8"))
        headings = [t for t in targets if not t[0].startswith(("fig:", "tbl:"))]
        captions = [t for t in targets if t[0].startswith(("fig:", "tbl:"))]

        numbers = {}
        for it in range(4):
            for span in soup.select("span.pg"):
                span.string = numbers.get(span["data-ref"], "00")
            html_path.write_text(str(soup), encoding="utf-8")
            print_pdf(html_path, pdf_path)
            body, found = locate(page_texts(pdf_path), headings, captions)
            new = {ref: str(p - body + 1) for ref, p in found.items()}
            if new == numbers:
                break
            numbers = new
        else:
            sys.exit("Os números de página não estabilizaram.")

        title = plain(soup.title) if soup.title else "Relatório"
        autores = "; ".join(d.get_text(strip=True) for d in soup.select(".capa-autores > div:not(.capa-rotulo)")[:-1])
        stamp(pdf_path, OUT, body, title, autores)
        n = len(PdfReader(str(OUT)).pages)
        print(f"PDF gerado em {OUT} ({n} páginas; corpo a partir da página {body + 1}; {it + 1} passagens)")


if __name__ == "__main__":
    main()
