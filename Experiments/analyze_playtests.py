"""
Análise dos testes com jogadores (R12, secção 9 do enunciado).

Uso:
    pip install pandas matplotlib
    python Experiments/analyze_playtests.py                       # lê Experiments/playtests
    python Experiments/analyze_playtests.py caminho/para/playtests

Entradas (gravadas pela aplicação durante as sessões, ver docs/playtests/PROTOCOLO.md):
  playtests.csv      uma linha por tentativa: desempenho e métricas estruturais do labirinto
  questionnaire.csv  respostas depois de cada labirinto (ligadas à tentativa por run_id)
  participants.csv   questionário final

Produz em <playtests>/analysis:
  tabelas_playtests.md       resumo por condição, correlações, consistência dos níveis, adaptativo, questionário final
  pt_blocks.png              dificuldade percebida, gosto e tempo por condição (geradores e níveis)
  pt_perceived_vs_score.png  dificuldade percebida × pontuação de dificuldade do labirinto
  pt_adaptive.png            nível adaptativo e dificuldade percebida ao longo do bloco adaptativo

Só entram tentativas feitas numa sessão e com o questionário respondido; o labirinto de treino fica de fora.
Com amostras pequenas os resultados são descritivos: médias ± desvio-padrão e correlações de Spearman.
"""
import sys
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
import numpy as np  # noqa: E402
import pandas as pd  # noqa: E402

DIR = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent / "playtests"
OUT = DIR / "analysis"

LIKERT = {
    "q_difficulty": "Dificuldade percebida",
    "q_enjoyment": "Gosto",
    "q_lost": "Perdido",
    "q_frustration": "Frustração",
    "q_replay": "Repetir",
}
FINAL_LABEL = {
    "q_games_experience": "Frequência com que joga videojogos",
    "q_puzzle_experience": "Experiência com labirintos / puzzles",
    "q_doors_keys": "Portas e chaves tornaram mais interessante",
    "q_guards": "Guardas tornaram mais interessante",
    "q_adaptive_fit": "A dificuldade adaptativa ajustou-se bem",
    "q_overall": "Gostou da experiência",
}
CONDITION_ORDER = [
    "gen:RecursiveBacktracker", "gen:Prim", "gen:RecursiveDivision", "gen:Genetic",
    "level:Easy", "level:Medium", "level:Hard", "adaptive",
]
CONDITION_LABEL = {
    "gen:RecursiveBacktracker": "Backtracker", "gen:Prim": "Prim", "gen:RecursiveDivision": "Rec. Division",
    "gen:Genetic": "GA (Engagement)", "level:Easy": "Fácil", "level:Medium": "Médio", "level:Hard": "Difícil",
    "adaptive": "Adaptativo",
}
BLOCK_LABEL = {"generators": "A: geradores", "levels": "B: níveis", "adaptive": "C: adaptativo"}


def label(condition):
    return CONDITION_LABEL.get(condition, condition)


def order_key(condition):
    return CONDITION_ORDER.index(condition) if condition in CONDITION_ORDER else len(CONDITION_ORDER)


def numeric(series):
    return pd.to_numeric(series, errors="coerce")


def mean_sd(series):
    s = numeric(series).dropna()
    if s.empty:
        return "–"
    if len(s) == 1:
        return f"{s.iloc[0]:.3g}"
    return f"{s.mean():.3g} ± {s.std(ddof=1):.2g}"


def spearman(x, y):
    """Correlação de Spearman (Pearson das ordens), sem depender do scipy."""
    d = pd.DataFrame({"x": numeric(x).to_numpy(), "y": numeric(y).to_numpy()}).dropna()
    if len(d) < 3 or d["x"].nunique() < 2 or d["y"].nunique() < 2:
        return float("nan"), len(d)
    return d["x"].rank().corr(d["y"].rank()), len(d)


def fmt_rho(rho):
    return "–" if pd.isna(rho) else f"{rho:+.2f}"


def to_markdown(df):
    cols = list(df.columns)
    lines = ["| " + " | ".join(str(c) for c in cols) + " |", "|" + "---|" * len(cols)]
    for _, r in df.iterrows():
        lines.append("| " + " | ".join(str(r[c]) for c in cols) + " |")
    return "\n".join(lines) + "\n"


# ---------------------------------------------------------------------------------------------------------------
# Dados
# ---------------------------------------------------------------------------------------------------------------

def load():
    runs_path, q_path = DIR / "playtests.csv", DIR / "questionnaire.csv"
    if not runs_path.exists() or not q_path.exists():
        return None
    ids = {"participant": str, "run_id": str, "session_id": str}
    runs = pd.read_csv(runs_path, dtype=ids)
    answers = pd.read_csv(q_path, dtype=ids)
    if "run_id" not in runs.columns:  # registo antigo, sem ligação ao questionário
        return None

    # o contexto da sessão vem do questionário; o desempenho e as métricas vêm do registo da tentativa
    keep = [c for c in runs.columns if c not in ("timestamp", "participant", "block", "trial", "condition")]
    data = answers.merge(runs[keep], on="run_id", how="inner")
    return data[data["block"] != "practice"].copy()


# ---------------------------------------------------------------------------------------------------------------
# Tabelas
# ---------------------------------------------------------------------------------------------------------------

def summary_table(data):
    rows = []
    for condition in sorted(data["condition"].unique(), key=order_key):
        g = data[data["condition"] == condition]
        done = g[g["completed"] == 1]
        block = g["block"].iloc[0]
        row = {
            "bloco": BLOCK_LABEL.get(block, block),
            "condição": label(condition),
            "n": len(g),
            "saída encontrada": f"{g['completed'].mean():.0%}",
            "apanhado": f"{g['caught'].mean():.0%}",
            "tempo s (concluídos)": mean_sd(done["time_s"]),
            "eficiência (concluídos)": mean_sd(done["efficiency"]),
            "movimentos": mean_sd(g["moves"]),
            "entradas em becos": mean_sd(g["dead_end_entries"]),
            "recuos": mean_sd(g["backtracks"]),
            "pontuação de dificuldade": mean_sd(g["difficulty_score"]),
        }
        for col, name in LIKERT.items():
            row[name] = mean_sd(g[col])
        rows.append(row)
    return pd.DataFrame(rows)


def correlation_table(data):
    pairs = [
        ("q_difficulty", "difficulty_score", "Dificuldade percebida × pontuação de dificuldade"),
        ("q_difficulty", "solution_length", "Dificuldade percebida × comprimento da solução"),
        ("q_difficulty", "dead_ends", "Dificuldade percebida × nº de becos"),
        ("q_difficulty", "decisions_on_path", "Dificuldade percebida × decisões no caminho"),
        ("q_difficulty", "time_s", "Dificuldade percebida × tempo"),
        ("q_difficulty", "dead_end_entries", "Dificuldade percebida × entradas em becos"),
        ("q_lost", "backtracks", "Sentir-se perdido × recuos"),
        ("q_lost", "dead_end_entries", "Sentir-se perdido × entradas em becos"),
        ("q_enjoyment", "q_difficulty", "Gosto × dificuldade percebida"),
        ("q_frustration", "q_difficulty", "Frustração × dificuldade percebida"),
        ("q_replay", "q_enjoyment", "Repetir × gosto"),
    ]
    rows = []
    for a, b, name in pairs:
        rho, n = spearman(data[a], data[b])
        rows.append({"relação": name, "ρ de Spearman": fmt_rho(rho), "n": n})
    return pd.DataFrame(rows)


def level_consistency(data):
    """Quantos participantes ordenaram os níveis como o modelo de dificuldade prevê."""
    lv = data[data["block"] == "levels"]
    needed = ["level:Easy", "level:Medium", "level:Hard"]
    if lv.empty:
        return None
    piv = lv.pivot_table(index="participant", columns="condition", values="q_difficulty", aggfunc="mean")
    if not all(c in piv.columns for c in needed):
        return None
    piv = piv.dropna(subset=needed)
    if piv.empty:
        return None
    e, m, h = piv["level:Easy"], piv["level:Medium"], piv["level:Hard"]
    rows = [
        {"critério": "Fácil < Difícil", "participantes": f"{int((e < h).sum())} / {len(piv)}"},
        {"critério": "Fácil ≤ Médio ≤ Difícil", "participantes": f"{int(((e <= m) & (m <= h)).sum())} / {len(piv)}"},
        {"critério": "Fácil < Médio < Difícil (estrito)", "participantes": f"{int(((e < m) & (m < h)).sum())} / {len(piv)}"},
    ]
    return pd.DataFrame(rows)


def adaptive_rows(data):
    ad = data[data["block"] == "adaptive"].copy()
    if ad.empty:
        return ad
    ad["level"] = numeric(ad["difficulty"].astype(str).str.replace("adaptive:", "", regex=False))
    ad["trial"] = numeric(ad["trial"])
    ad = ad.sort_values(["participant", "trial"])
    ad["step"] = ad.groupby("participant").cumcount() + 1
    return ad


def adaptive_table(ad):
    rows = []
    for step, g in ad.groupby("step"):
        rows.append({
            "labirinto adaptativo": int(step),
            "n": len(g),
            "nível (0 = Fácil, 1 = Expert)": mean_sd(g["level"]),
            "saída encontrada": f"{g['completed'].mean():.0%}",
            "eficiência (concluídos)": mean_sd(g.loc[g["completed"] == 1, "efficiency"]),
            "dificuldade percebida": mean_sd(g["q_difficulty"]),
            "gosto": mean_sd(g["q_enjoyment"]),
        })
    return pd.DataFrame(rows)


def final_tables():
    path = DIR / "participants.csv"
    if not path.exists():
        return None, None
    p = pd.read_csv(path, dtype={"participant": str, "session_id": str})
    if p.empty:
        return None, None
    rows = []
    for col in [c for c in p.columns if c.startswith("q_")]:
        s = numeric(p[col]).dropna()
        rows.append({
            "pergunta": FINAL_LABEL.get(col, col),
            "n": len(s),
            "média ± dp": mean_sd(s),
            "mediana": "–" if s.empty else f"{s.median():.3g}",
        })
    favourites = None
    if "favourite_condition" in p.columns:
        fav = p["favourite_condition"].dropna().map(label).value_counts()
        if not fav.empty:
            favourites = pd.DataFrame({"labirinto preferido": fav.index, "participantes": fav.values})
    return pd.DataFrame(rows), favourites


# ---------------------------------------------------------------------------------------------------------------
# Gráficos
# ---------------------------------------------------------------------------------------------------------------

def plot_blocks(data):
    blocks = [b for b in ("generators", "levels") if (data["block"] == b).any()]
    if not blocks:
        return
    panels = [("q_difficulty", "Dificuldade percebida (1–5)", False),
              ("q_enjoyment", "Gosto (1–5)", False),
              ("time_s", "Tempo até à saída (s)", True)]
    fig, axes = plt.subplots(len(blocks), len(panels), figsize=(4.6 * len(panels), 3.9 * len(blocks)), squeeze=False)
    for r, block in enumerate(blocks):
        sub = data[data["block"] == block]
        conditions = sorted(sub["condition"].unique(), key=order_key)
        for c, (col, title, completed_only) in enumerate(panels):
            ax = axes[r][c]
            src = sub[sub["completed"] == 1] if completed_only else sub
            values = []
            for cond in conditions:
                v = numeric(src.loc[src["condition"] == cond, col]).dropna().to_numpy()
                values.append(v if len(v) else np.array([np.nan]))
            ax.boxplot(values, showmeans=True)
            ax.set_xticks(range(1, len(conditions) + 1))
            ax.set_xticklabels([label(x) for x in conditions], rotation=25, ha="right", fontsize=8)
            ax.set_title(f"{BLOCK_LABEL[block]} · {title}", fontsize=9)
            if col.startswith("q_"):
                ax.set_ylim(0.5, 5.5)
            ax.grid(axis="y", alpha=0.3)
    fig.tight_layout()
    fig.savefig(OUT / "pt_blocks.png", dpi=150)
    plt.close(fig)


def plot_perceived_vs_score(data):
    rng = np.random.default_rng(0)  # pequeno desvio vertical para os pontos com a mesma resposta não se sobreporem
    fig, ax = plt.subplots(figsize=(6.5, 4.5))
    for block in [b for b in ("generators", "levels", "adaptive") if (data["block"] == b).any()]:
        g = data[data["block"] == block]
        y = numeric(g["q_difficulty"]) + rng.uniform(-0.12, 0.12, len(g))
        ax.scatter(numeric(g["difficulty_score"]), y, s=24, alpha=0.75, label=BLOCK_LABEL.get(block, block))
    rho, n = spearman(data["difficulty_score"], data["q_difficulty"])
    ax.set_title(f"Dificuldade percebida × pontuação de dificuldade (ρ = {fmt_rho(rho)}, n = {n})", fontsize=9)
    ax.set_xlabel("Pontuação de dificuldade do labirinto (0–1)")
    ax.set_ylabel("Dificuldade percebida (1–5)")
    ax.set_ylim(0.5, 5.5)
    ax.grid(alpha=0.3)
    ax.legend(fontsize=8)
    fig.tight_layout()
    fig.savefig(OUT / "pt_perceived_vs_score.png", dpi=150)
    plt.close(fig)


def plot_adaptive(ad):
    if ad.empty:
        return
    fig, axes = plt.subplots(1, 2, figsize=(10, 4))
    for pid, g in ad.groupby("participant"):
        axes[0].plot(g["step"], g["level"], marker="o", alpha=0.7, label=pid)
        axes[1].plot(g["step"], numeric(g["q_difficulty"]), marker="o", alpha=0.7)
    axes[0].set_title("Nível adaptativo no início de cada labirinto", fontsize=9)
    axes[0].set_ylabel("Nível (0 = Fácil, 1 = Expert)")
    axes[0].set_ylim(-0.05, 1.05)
    axes[1].set_title("Dificuldade percebida", fontsize=9)
    axes[1].set_ylabel("1–5")
    axes[1].set_ylim(0.5, 5.5)
    for ax in axes:
        ax.set_xlabel("Labirinto do bloco adaptativo")
        ax.set_xticks(sorted(ad["step"].unique()))
        ax.grid(alpha=0.3)
    if ad["participant"].nunique() <= 12:
        axes[0].legend(fontsize=7, ncol=2)
    fig.tight_layout()
    fig.savefig(OUT / "pt_adaptive.png", dpi=150)
    plt.close(fig)


# ---------------------------------------------------------------------------------------------------------------

def main():
    data = load()
    if data is None or data.empty:
        print(f"Sem dados de sessões em {DIR}: faltam playtests.csv / questionnaire.csv ou ainda não há respostas.")
        return
    OUT.mkdir(parents=True, exist_ok=True)

    parts = [
        "# Testes com jogadores\n",
        f"Participantes: {data['participant'].nunique()} · tentativas analisadas: {len(data)} "
        "(sem o labirinto de treino; só tentativas com questionário respondido)\n",
        "## Resumo por condição\n",
        "Valores: média ± desvio-padrão. Escalas de 1 a 5.\n",
        to_markdown(summary_table(data)),
        "## Correlações (todas as tentativas analisadas)\n",
        "Cada participante contribui com várias tentativas, por isso as observações não são independentes; "
        "as correlações são descritivas.\n",
        to_markdown(correlation_table(data)),
    ]

    consistency = level_consistency(data)
    if consistency is not None:
        parts += ["## Bloco B: ordenação dos níveis pela dificuldade percebida\n", to_markdown(consistency)]

    ad = adaptive_rows(data)
    if not ad.empty:
        parts += ["## Bloco C: dificuldade adaptativa\n", to_markdown(adaptive_table(ad))]

    final, favourites = final_tables()
    if final is not None:
        parts += ["## Questionário final\n", to_markdown(final)]
    if favourites is not None:
        parts += ["## Labirinto preferido (bloco A)\n", to_markdown(favourites)]

    (OUT / "tabelas_playtests.md").write_text("\n".join(parts), encoding="utf-8")
    plot_blocks(data)
    plot_perceived_vs_score(data)
    plot_adaptive(ad)
    print(f"Tabelas e gráficos em {OUT}")


if __name__ == "__main__":
    main()
