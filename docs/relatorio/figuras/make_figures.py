"""
Figuras do relatório que não saem de Experiments/analyze.py.

Uso: python docs/relatorio/figuras/make_figures.py mazes.json
mazes.json: labirintos 20×20 (seed 1000) exportados pelo código C# (walls, start, exit, path, bfs, astar).
Produz: exemplos_labirintos.png, exploracao_bfs_astar.png, fsm_guardas.png
"""
import json
import sys
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt  # noqa: E402
from matplotlib.patches import FancyArrowPatch, FancyBboxPatch, Rectangle  # noqa: E402

OUT = Path(__file__).resolve().parent
N, E, S, W = 1, 2, 4, 8
WALL = "#1f2933"
PATH = "#c2410c"
EXPL = "#93c5fd"
plt.rcParams.update({"font.family": "Liberation Serif", "font.size": 10})


def draw_maze(ax, m, path=True, explored=None, title=None):
    w, h = m["w"], m["h"]
    if explored:
        for x, y in explored:
            ax.add_patch(Rectangle((x, y), 1, 1, color=EXPL, lw=0))
    if path:
        xs = [p[0] + 0.5 for p in m["path"]]
        ys = [p[1] + 0.5 for p in m["path"]]
        ax.plot(xs, ys, color=PATH, lw=1.6, solid_capstyle="round", zorder=3)
    for (x, y), c in ((m["start"], "#15803d"), (m["exit"], "#b91c1c")):
        ax.add_patch(Rectangle((x + 0.18, y + 0.18), 0.64, 0.64, color=c, zorder=4))
    segs = []
    for i, wm in enumerate(m["walls"]):
        x, y = i % w, i // w
        if wm & S:
            segs.append(((x, x + 1), (y, y)))
        if wm & W:
            segs.append(((x, x), (y, y + 1)))
        if y == h - 1 and wm & N:
            segs.append(((x, x + 1), (y + 1, y + 1)))
        if x == w - 1 and wm & E:
            segs.append(((x + 1, x + 1), (y, y + 1)))
    for xs, ys in segs:
        ax.plot(xs, ys, color=WALL, lw=1.1, solid_capstyle="projecting", zorder=5)
    ax.set_xlim(-0.3, w + 0.3)
    ax.set_ylim(-0.3, h + 0.3)
    ax.set_aspect("equal")
    ax.axis("off")
    if title:
        ax.set_title(title, fontsize=10)


def examples(mazes):
    fig = plt.figure(figsize=(10, 7.4))
    gs = fig.add_gridspec(2, 6)
    slots = [gs[0, 0:2], gs[0, 2:4], gs[0, 4:6], gs[1, 1:3], gs[1, 3:5]]
    for slot, m in zip(slots, mazes):
        draw_maze(fig.add_subplot(slot), m, title=f"{m['name']}\nsolução: {len(m['path'])} células")
    fig.tight_layout()
    fig.savefig(OUT / "exemplos_labirintos.png", dpi=200, bbox_inches="tight", pad_inches=0.05)
    plt.close(fig)


def exploration(mazes):
    sel = [m for m in mazes if m["name"].startswith(("Prim", "AG"))]
    fig, axes = plt.subplots(1, 4, figsize=(12, 3.4))
    k = 0
    for m in sel:
        for key, label in (("bfs", "BFS"), ("astar", "A*")):
            draw_maze(axes[k], m, explored=m[key],
                      title=f"{m['name']} — {label}\n{len(m[key])} nós explorados")
            k += 1
    fig.tight_layout()
    fig.savefig(OUT / "exploracao_bfs_astar.png", dpi=200, bbox_inches="tight", pad_inches=0.05)
    plt.close(fig)


def fsm():
    fig, ax = plt.subplots(figsize=(7.2, 3.6))
    pos = {"Patrulha": (1.2, 3), "Perseguição": (6.8, 3), "Busca": (6.8, 0.6), "Regresso": (1.2, 0.6)}
    for name, (x, y) in pos.items():
        ax.add_patch(FancyBboxPatch((x - 1.0, y - 0.35), 2.0, 0.7, boxstyle="round,pad=0.05,rounding_size=0.3",
                                    fc="#eef2f7", ec="#12355b", lw=1.3))
        ax.text(x, y, name, ha="center", va="center", fontsize=11, weight="bold", color="#12355b")

    def arrow(a, b, label, rad=0.0, lx=0, ly=0, color="#1f2933"):
        ax.add_patch(FancyArrowPatch(a, b, arrowstyle="-|>", mutation_scale=13, lw=1.1, color=color,
                                     connectionstyle=f"arc3,rad={rad}"))
        mx, my = (a[0] + b[0]) / 2 + lx, (a[1] + b[1]) / 2 + ly
        ax.text(mx, my, label, ha="center", va="center", fontsize=9, style="italic", color=color,
                bbox=dict(fc="white", ec="none", pad=1))

    arrow((2.25, 3), (5.75, 3), "vê o jogador", ly=0.22)
    arrow((6.8, 2.6), (6.8, 1.0), "chega à última\nposição vista", lx=0.95)
    arrow((5.75, 0.6), (2.25, 0.6), "8 passos sem o ver", ly=-0.25)
    arrow((1.2, 1.0), (1.2, 2.6), "chega à rota", lx=-0.75)
    arrow((6.45, 1.0), (6.45, 2.6), "", color="#b91c1c")
    arrow((2.2, 0.95), (5.9, 2.65), "vê o jogador", color="#b91c1c", ly=0.05)
    ax.text(5.95, 1.8, "vê o\njogador", ha="center", va="center", fontsize=9, style="italic", color="#b91c1c")
    ax.set_xlim(-0.2, 8.6)
    ax.set_ylim(0, 3.6)
    ax.axis("off")
    fig.tight_layout()
    fig.savefig(OUT / "fsm_guardas.png", dpi=200, bbox_inches="tight", pad_inches=0.05)
    plt.close(fig)


if __name__ == "__main__":
    data = json.loads(Path(sys.argv[1]).read_text(encoding="utf-8"))
    examples(data)
    exploration(data)
    fsm()
    print("Figuras em", OUT)
