"""
Análise dos resultados das experiências (secção 8 do enunciado).

Uso:
    pip install pandas matplotlib
    python Experiments/analyze.py                  # lê Experiments/results
    python Experiments/analyze.py caminho/para/results

Produz em <results>/plots:
  - tabelas_geracao.md / tabelas_resolucao.md  (média ± desvio-padrão, prontas a colar no relatório)
  - boxplot_<métrica>.png                         (distribuição por algoritmo e dimensão)
  - bars_<métrica>.png                            (média ± desvio-padrão)
  - solvers_<métrica>.png                         (comparação dos solvers por dimensão)
  - ga_convergence.png                            (fitness média do melhor indivíduo por geração)
  - hist_solution_ratio.png                       (distribuição do comprimento relativo da solução)
  - lockkey_*.png, tabelas_portas_chaves.md       (desvio imposto pelas chaves, R09)
  - npc_*.png, tabelas_npc.md                     (taxa de captura pelos guardas, R10)
  - expressive_range.png                          (análise de expressividade: becos × comprimento da solução)
"""
import sys
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
import pandas as pd  # noqa: E402

RESULTS = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent / "results"
PLOTS = RESULTS / "plots"

GEN_METRICS = {
    "gen_time_ms": "Tempo de geração (ms)",
    "solution_length": "Comprimento da solução (células)",
    "solution_ratio": "Solução / nº de células",
    "dead_end_ratio": "Rácio de becos sem saída",
    "branching_factor": "Fator de ramificação",
    "decisions_on_path": "Decisões no caminho",
    "mean_dead_end_depth": "Profundidade média dos becos",
    "tortuosity": "Tortuosidade",
    "difficulty_score": "Pontuação de dificuldade",
}
SOLVE_METRICS = {
    "nodes_explored": "Nós explorados",
    "explored_ratio": "Fração do labirinto explorada",
    "max_frontier": "Fronteira máxima (memória)",
    "time_ms": "Tempo de execução (ms)",
    "path_length": "Comprimento do caminho",
}


def mean_std_table(df, group, metrics):
    rows = []
    for key, g in df.groupby(group, sort=False):
        key = key if isinstance(key, tuple) else (key,)
        row = dict(zip(group, key))
        for m in metrics:
            row[m] = f"{g[m].mean():.3g} ± {g[m].std(ddof=1):.2g}"
        rows.append(row)
    return pd.DataFrame(rows)


def rate(df, column, name):
    """Proporção de 1s por algoritmo × dimensão, formatada em percentagem."""
    r = df.groupby(["algorithm", "size"], sort=False)[column].mean().rename(name).reset_index()
    r[name] = r[name].map(lambda v: f"{v:.0%}")
    return r


def to_markdown(df):
    cols = list(df.columns)
    lines = ["| " + " | ".join(cols) + " |", "|" + "---|" * len(cols)]
    for _, r in df.iterrows():
        lines.append("| " + " | ".join(str(r[c]) for c in cols) + " |")
    return "\n".join(lines) + "\n"


def boxplot(df, metric, label, by="algorithm"):
    sizes = sorted(df["size"].unique())
    algos = list(dict.fromkeys(df[by]))
    fig, axes = plt.subplots(1, len(sizes), figsize=(max(5, 0.4 * len(algos)) * len(sizes), 5), sharey=False)
    axes = axes if len(sizes) > 1 else [axes]
    for ax, size in zip(axes, sizes):
        sub = df[df["size"] == size]
        ax.boxplot([sub[sub[by] == a][metric] for a in algos], showmeans=True)
        ax.set_xticks(range(1, len(algos) + 1))
        ax.set_xticklabels(algos, rotation=40, ha="right", fontsize=8)
        ax.set_title(f"{size}×{size}")
        ax.grid(axis="y", alpha=0.3)
    axes[0].set_ylabel(label)
    fig.tight_layout()
    fig.savefig(PLOTS / f"boxplot_{metric}.png", dpi=150)
    plt.close(fig)


def grouped_bars(df, metric, label, series, fname):
    sizes = sorted(df["size"].unique())
    names = list(dict.fromkeys(df[series]))
    width = 0.8 / len(names)
    fig, ax = plt.subplots(figsize=(9, 4.5))
    for i, name in enumerate(names):
        sub = df[df[series] == name].groupby("size")[metric]
        means = [sub.mean().get(s, 0) for s in sizes]
        stds = [sub.std(ddof=1).get(s, 0) for s in sizes]
        xs = [j + i * width - 0.4 + width / 2 for j in range(len(sizes))]
        ax.bar(xs, means, width, yerr=stds, capsize=2, label=name)
    ax.set_xticks(range(len(sizes)))
    ax.set_xticklabels([f"{s}×{s}" for s in sizes])
    ax.set_ylabel(label)
    ax.legend(fontsize=7, ncol=2)
    ax.grid(axis="y", alpha=0.3)
    fig.tight_layout()
    fig.savefig(PLOTS / fname, dpi=150)
    plt.close(fig)


def main():
    PLOTS.mkdir(parents=True, exist_ok=True)
    gen = pd.read_csv(RESULTS / "generation.csv")
    sol = pd.read_csv(RESULTS / "solving.csv")
    div = pd.read_csv(RESULTS / "diversity.csv")

    # ---- tabelas ----
    tg = mean_std_table(gen, ["algorithm", "size"], list(GEN_METRICS))
    tg = tg.merge(div.rename(columns={"mean_pairwise_distance": "diversity"})[["algorithm", "size", "diversity"]],
                  on=["algorithm", "size"], how="left")
    success = gen.groupby(["algorithm", "size"], sort=False)["solvable"].mean().rename("success_rate").reset_index()
    tg = tg.merge(success, on=["algorithm", "size"], how="left")
    (PLOTS / "tabelas_geracao.md").write_text(to_markdown(tg), encoding="utf-8")

    sol["optimal"] = (sol["success"] == 1) & (sol["path_length"] == sol["optimal_length"])
    ts = mean_std_table(sol, ["size", "solver"], list(SOLVE_METRICS))
    rates = sol.groupby(["size", "solver"], sort=False).agg(success_rate=("success", "mean"), optimal_rate=("optimal", "mean")).reset_index()
    ts = ts.merge(rates, on=["size", "solver"])
    (PLOTS / "tabelas_resolucao.md").write_text(to_markdown(ts), encoding="utf-8")

    ts_alg = mean_std_table(sol, ["algorithm", "size", "solver"], ["nodes_explored", "time_ms"])
    (PLOTS / "tabelas_resolucao_por_gerador.md").write_text(to_markdown(ts_alg), encoding="utf-8")

    # ---- gráficos de geração ----
    for m, label in GEN_METRICS.items():
        boxplot(gen, m, label)
        grouped_bars(gen, m, label, "algorithm", f"bars_{m}.png")

    # ---- gráficos de resolução ----
    for m, label in SOLVE_METRICS.items():
        grouped_bars(sol, m, label, "solver", f"solvers_{m}.png")
    boxplot(sol[sol["size"] == sol["size"].max()].assign(alg_solver=lambda d: d["solver"] + " / " + d["algorithm"].str.replace("Randomized ", "").str.replace("Genetic ", "GA ")),
            "nodes_explored", "Nós explorados", by="alg_solver")

    # ---- distribuição ----
    fig, ax = plt.subplots(figsize=(8, 4.5))
    big = gen[gen["size"] == gen["size"].max()]
    for name, g in big.groupby("algorithm", sort=False):
        ax.hist(g["solution_ratio"], bins=15, alpha=0.5, label=name)
    ax.set_xlabel("Solução / nº de células")
    ax.set_ylabel("Nº de labirintos")
    ax.set_title(f"Distribuição do comprimento da solução ({big['size'].iloc[0]}×{big['size'].iloc[0]})")
    ax.legend(fontsize=7)
    fig.tight_layout()
    fig.savefig(PLOTS / "hist_solution_ratio.png", dpi=150)
    plt.close(fig)

    # ---- expressive range (análise de expressividade): 1 ponto por labirinto ----
    sizes = sorted(gen["size"].unique())
    fig, axes = plt.subplots(1, len(sizes), figsize=(5.5 * len(sizes), 5))
    axes = axes if len(sizes) > 1 else [axes]
    for ax, size in zip(axes, sizes):
        for name, g in gen[gen["size"] == size].groupby("algorithm", sort=False):
            ax.scatter(g["dead_end_ratio"], g["solution_ratio"], s=14, alpha=0.7, label=name)
        ax.set_title(f"{size}×{size}")
        ax.set_xlabel("Rácio de becos sem saída")
        ax.grid(alpha=0.3)
    axes[0].set_ylabel("Solução / nº de células")
    axes[-1].legend(fontsize=7)
    fig.suptitle("Expressive range: cada ponto é um labirinto")
    fig.tight_layout()
    fig.savefig(PLOTS / "expressive_range.png", dpi=150)
    plt.close(fig)

    # ---- portas e chaves (R09) ----
    lk_path = RESULTS / "lock_key.csv"
    if lk_path.exists():
        lk = pd.read_csv(lk_path)
        if not lk.empty:
            tl = mean_std_table(lk, ["algorithm", "size"], ["doors_placed", "base_steps", "steps_with_keys", "detour", "detour_ratio", "states_explored"])
            tl = tl.merge(rate(lk, "solvable", "solvable_rate"), on=["algorithm", "size"])
            (PLOTS / "tabelas_portas_chaves.md").write_text(to_markdown(tl), encoding="utf-8")
            grouped_bars(lk, "detour_ratio", "Passos com chaves / passos diretos", "algorithm", "lockkey_detour_ratio.png")
            grouped_bars(lk, "states_explored", "Estados explorados (célula, chaves)", "algorithm", "lockkey_states.png")

    # ---- guardas / NPCs (R10) ----
    npc_path = RESULTS / "npc.csv"
    if npc_path.exists():
        npc = pd.read_csv(npc_path)
        if not npc.empty:
            tn = mean_std_table(npc, ["algorithm", "size"], ["player_steps", "times_spotted", "min_distance"])
            tn = tn.merge(rate(npc, "caught", "capture_rate"), on=["algorithm", "size"])
            (PLOTS / "tabelas_npc.md").write_text(to_markdown(tn), encoding="utf-8")
            grouped_bars(npc, "caught", "Taxa de captura do jogador-robô", "algorithm", "npc_capture_rate.png")
            grouped_bars(npc, "times_spotted", "Vezes que os guardas viram o jogador", "algorithm", "npc_times_spotted.png")

    # ---- convergência do GA ----
    conv_path = RESULTS / "ga_convergence.csv"
    if conv_path.exists():
        conv = pd.read_csv(conv_path)
        if not conv.empty:
            sizes = sorted(conv["size"].unique())
            fig, axes = plt.subplots(1, len(sizes), figsize=(5 * len(sizes), 4), sharey=True)
            axes = axes if len(sizes) > 1 else [axes]
            for ax, size in zip(axes, sizes):
                for name, g in conv[conv["size"] == size].groupby("algorithm", sort=False):
                    curve = g.groupby("generation")["best_fitness"].agg(["mean", "std"])
                    ax.plot(curve.index, curve["mean"], label=name)
                    ax.fill_between(curve.index, curve["mean"] - curve["std"], curve["mean"] + curve["std"], alpha=0.2)
                ax.set_title(f"{size}×{size}")
                ax.set_xlabel("Geração")
                ax.grid(alpha=0.3)
            axes[0].set_ylabel("Melhor fitness (média ± dp)")
            axes[0].legend(fontsize=7)
            fig.tight_layout()
            fig.savefig(PLOTS / "ga_convergence.png", dpi=150)
            plt.close(fig)

    print(f"Tabelas e gráficos em {PLOTS}")


if __name__ == "__main__":
    main()
