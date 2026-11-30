# Maze Generation — Geração Procedural de Labirintos em Unity

Trabalho prático da disciplina de **Inteligência Artificial para Jogos** (tema *Generating Content*, 2026).

O objetivo é desenvolver em **Unity / C#** um sistema que gera labirintos com métodos de **PCG construtivos** e **baseados em pesquisa**, resolve-os com **agentes de pesquisa** (BFS, A\*, Dijkstra), modela a **dificuldade** e compara experimentalmente os algoritmos.

O enunciado completo está em [`docs/enunciado-Generating_Content-2026.pdf`](docs/enunciado-Generating_Content-2026.pdf).

## Requisitos

| ID  | Requisito | Prioridade | Estado |
|-----|-----------|------------|:------:|
| R01 | Implementar pelo menos dois algoritmos de geração procedural: um construtivo e um baseado em pesquisa | Obrigatório | ✅ |
| R02 | Gerar labirintos de diferentes dimensões (10×10, 20×20, 30×30, …) | Obrigatório | ✅ |
| R03 | Garantir a existência de um caminho entre a entrada e a saída | Obrigatório | ✅ |
| R04 | Implementar pelo menos dois algoritmos de resolução (BFS e A\*) | Obrigatório | ✅ |
| R05 | Definir métricas para avaliar a complexidade dos labirintos | Obrigatório | ✅ |
| R06 | Comparar o desempenho dos algoritmos através de experiências | Obrigatório | ✅ |
| R07 | Implementar uma função de fitness para o algoritmo baseado em pesquisa | Obrigatório | ✅ |
| R08 | Desenvolver uma interface gráfica em Unity para visualizar os resultados | Obrigatório | ✅ |
| R09 | Implementar obstáculos, portas ou chaves | Extensão | ☐ |
| R10 | Desenvolver agentes inteligentes (NPCs) | Extensão | ☐ |
| R11 | Implementar dificuldade adaptativa | Extensão | ✅ |
| R12 | Realizar testes com jogadores e recolher feedback | Extensão avançada | 🟡 registo pronto, falta o questionário |

## Como usar

### Aplicação (Play)
Abre `Assets/Scenes/MazeScene.unity` e carrega em **Play**. A aplicação (`MazeApp`) é criada automaticamente — não é preciso configurar nada na cena. O painel da esquerda permite:

- **Geração** — escolher o algoritmo, dimensão, seed, *braid* (ciclos), colocação da entrada/saída, ou um **nível de dificuldade** (Fácil → Expert). No GA escolhe-se a função de fitness e os parâmetros; a curva de convergência aparece no painel.
- **Métricas** — todas as métricas estruturais do labirinto gerado.
- **Resolução** — animar BFS / DFS / Dijkstra / A\* (células exploradas a azul, caminho a amarelo) e comparar os 4 solvers numa tabela.
- **Jogar** — setas/WASD. Regista tempo, movimentos, entradas em becos e recuos em `Experiments/playtests/playtests.csv`. Com **dificuldade adaptativa** o labirinto seguinte ajusta-se ao desempenho.
- **Experiências** — corre a bateria completa sem bloquear a interface.

### Experiências (Editor)
**Tools ▸ Maze PCG ▸ Experiências** — escolher geradores, fitness do GA, dimensões e nº de seeds (30 por omissão). Os CSV vão para `Experiments/results/`:

| Ficheiro | Conteúdo |
|---|---|
| `generation.csv` | 1 linha por labirinto: tempo de geração e todas as métricas |
| `solving.csv` | 1 linha por labirinto × solver: nós explorados, iterações, fronteira máx., tempo, caminho |
| `ga_convergence.csv` | melhor/média da fitness por geração |
| `diversity.csv` | diversidade (distância de Hamming média entre pares) |
| `summary_*.csv` | média, desvio-padrão, mín. e máx. por algoritmo × dimensão (× solver) |

Depois, para gerar tabelas (Markdown) e gráficos para o relatório:

```bash
pip install pandas matplotlib
python Experiments/analyze.py
```

### Testes
**Window ▸ General ▸ Test Runner ▸ EditMode ▸ Run All** (40 testes: labirintos perfeitos e solúveis, determinismo por seed, otimalidade dos solvers, métricas, dificuldade).

## Algoritmos

**Geração construtiva** (`Generation/Constructive`) — todos produzem labirintos perfeitos (árvores de cobertura), logo existe sempre caminho (R03):
- *Recursive Backtracker* (DFS) — corredores longos, poucos ramos
- *Randomized Prim* — muitos ramos curtos e becos
- *Randomized Kruskal* (Union-Find) — semelhante ao Prim
- *Recursive Division* — corredores retos, estrutura em "caixas"

**Geração baseada em pesquisa** (`Generation/SearchBased`) — **Algoritmo Genético** com representação indireta: o genoma é um peso por parede interna; a descodificação faz Kruskal pelos pesos (árvore de cobertura mínima) e abre também as paredes com peso abaixo de um limiar (ciclos). Qualquer genoma dá um labirinto válido e ligado. Torneio, crossover de 2 pontos, mutação gaussiana, elitismo. Funções de fitness (R07):
- `SolutionLength` — maximizar a solução (tende a "serpentes")
- `Complexity` — solução longa + becos + decisões
- `Engagement` — decisões, ramos sem saída profundos, viragens
- `TargetDifficulty` — aproximar o perfil-alvo de um nível de dificuldade

**Pós-processamento** — *braiding* (remove becos → caminhos alternativos) e colocação da entrada/saída (cantos, mais distante, diâmetro).

**Resolução** (`Solving`) — BFS, DFS, Dijkstra (heap binário) e A\* (Manhattan).

**Dificuldade** (`Difficulty`) — 4 perfis (10×10 → 40×40) com *braid*, colocação da saída, valores-alvo e intervalo de pontuação; *generate-and-test* para os construtivos e fitness-alvo para o GA. `AdaptiveDifficulty` ajusta um nível contínuo com base na eficiência e rapidez do jogador.

## Métricas (`Metrics/MazeMetrics.cs`)

| Métrica | Definição |
|---|---|
| Comprimento da solução | células do caminho mais curto entre entrada e saída |
| Tortuosidade | passos da solução / distância de Manhattan |
| Becos sem saída | células com uma única abertura (rácio = / nº de células) |
| Interseções / fator de ramificação | células com ≥3 aberturas / média de (aberturas − 1) nas células que não são becos |
| Ciclos | nº ciclomático (arestas − células + componentes) = caminhos alternativos |
| Decisões no caminho | células da solução onde há ≥2 opções para avançar |
| Profundidade dos becos | comprimento dos ramos sem saída até à interseção mais próxima |
| Pontuação de dificuldade | 30% dimensão + 25% solução + 20% decisões + 15% becos + 10% ausência de ciclos |
| Diversidade | distância de Hamming normalizada entre paredes, média sobre pares |

## Como abrir o projeto no Unity

1. Clonar o repositório.
2. No **Unity Hub** → **Add** → **Add project from disk** → selecionar a pasta do repositório.
3. Usar a versão do Unity da equipa: **Unity 6.6 (6000.6.11f1)**. Todos os membros devem usar a mesma versão. Na primeira abertura o Unity cria `ProjectSettings/` e `Packages/` — **devem ser commitados**.
4. Em *Edit → Project Settings → Editor* confirmar **Version Control: Visible Meta Files** e **Asset Serialization: Force Text**.

> As pastas `Library/`, `Temp/`, `Logs/` e `UserSettings/` são geradas localmente e estão no `.gitignore`.

## Relatório

O esqueleto do relatório, com a estrutura sugerida no enunciado, está em [`docs/relatorio/RELATORIO.md`](docs/relatorio/RELATORIO.md).
