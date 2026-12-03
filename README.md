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
| R09 | Implementar obstáculos, portas ou chaves | Extensão | ✅ |
| R10 | Desenvolver agentes inteligentes (NPCs) | Extensão | ✅ |
| R11 | Implementar dificuldade adaptativa | Extensão | ✅ |
| R12 | Realizar testes com jogadores e recolher feedback | Extensão avançada | ✅ estudo piloto com 2 jogadores (relatório, cap. 8) |

## Como usar

### Aplicação (Play)
Abre `Assets/Scenes/MazeScene.unity` e carrega em **Play**. A aplicação (`MazeApp`) é criada automaticamente — não é preciso configurar nada na cena. O painel da esquerda permite:

- **Geração** — escolher o algoritmo, dimensão, seed, *braid* (ciclos), colocação da entrada/saída, ou um **nível de dificuldade** (Fácil → Expert). No GA escolhe-se a função de fitness e os parâmetros; a curva de convergência aparece no painel.
- **Métricas** — todas as métricas estruturais do labirinto gerado.
- **Resolução** — animar BFS / DFS / Dijkstra / A\* (células exploradas a azul, caminho a amarelo) e comparar os 4 solvers numa tabela.
- **Jogar** — setas/WASD. Regista tempo, movimentos, entradas em becos, recuos e as métricas do labirinto em `Experiments/playtests/playtests.csv`. Com **dificuldade adaptativa** o labirinto seguinte ajusta-se ao desempenho.
- **Teste com jogadores (R12)** — sessão guiada para um participante (ver abaixo).
- **Experiências** — corre a bateria completa sem bloquear a interface.

### Testes com jogadores (R12)
No painel **"Teste com jogadores (R12)"** escolhe-se o código do participante (é sugerido o próximo livre: P01, P02, …)
e carrega-se em **Iniciar sessão**. A partir daí o painel só mostra o jogo e os questionários, sem nomes de geradores
nem métricas:

1. **Treino** — 1 labirinto pequeno com 1 porta e 1 guarda; não entra na análise.
2. **Bloco A** — 4 geradores (Backtracker, Prim, Recursive Division, GA) em 20×20, sem portas nem guardas.
3. **Bloco B** — níveis Fácil, Médio e Difícil.
4. **Bloco C** — 3 labirintos com dificuldade adaptativa.

A ordem dentro dos blocos A e B é contrabalançada (quadrados latinos de Williams). Cada labirinto tem uma tentativa e um
máximo de 5 minutos, seguido de 5 perguntas de 1 a 5: dificuldade, gosto, sentir-se perdido, frustração e vontade de
repetir. No fim há um questionário final.

O protocolo completo (guião, consentimento, questionário e plano de análise) está em
[`docs/playtests/PROTOCOLO.md`](docs/playtests/PROTOCOLO.md). Os registos ficam em `Experiments/playtests/`:

| Ficheiro | Conteúdo |
|---|---|
| `playtests.csv` | 1 linha por tentativa: participante, condição, métricas do labirinto, resultado, tempo, movimentos, entradas em becos, recuos, chaves, guardas |
| `questionnaire.csv` | respostas depois de cada labirinto (ligadas à tentativa por `run_id`) |
| `participants.csv` | questionário final e labirinto preferido |

```bash
python Experiments/analyze_playtests.py   # tabelas e gráficos em Experiments/playtests/analysis/
```

### Experiências (Editor)
**Tools ▸ Maze PCG ▸ Experiências** — escolher geradores, fitness do GA, dimensões e nº de seeds (30 por omissão). Os CSV vão para `Experiments/results/`:

| Ficheiro | Conteúdo |
|---|---|
| `generation.csv` | 1 linha por labirinto: tempo de geração e todas as métricas |
| `solving.csv` | 1 linha por labirinto × solver: nós explorados, iterações, fronteira máx., tempo, caminho |
| `ga_convergence.csv` | melhor/média da fitness por geração |
| `diversity.csv` | diversidade (distância de Hamming média entre pares) |
| `lock_key.csv` | portas e chaves: passos diretos vs. com chaves, desvio, estados explorados |
| `npc.csv` | guardas: um jogador-robô segue o caminho ótimo; captura, passo da captura, vezes visto, distância mínima |
| `summary_*.csv` | média, desvio-padrão, mín. e máx. por algoritmo × dimensão (× solver) |

Depois, para gerar tabelas (Markdown) e gráficos para o relatório:

```bash
pip install pandas matplotlib
python Experiments/analyze.py
```

### Testes
**Window ▸ General ▸ Test Runner ▸ EditMode ▸ Run All** (74 testes: labirintos perfeitos e solúveis, determinismo por seed, otimalidade dos solvers, métricas, dificuldade, portas e chaves, guardas, contrabalançamento e registos das sessões de teste).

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

**Portas e chaves — R09** (`Puzzles/LockAndKey.cs`):
- As portas são colocadas em passagens do caminho de solução que são *pontes* (sem elas a saída fica inalcançável), por isso não podem ser contornadas, mesmo em labirintos com ciclos.
- A chave *i* é colocada na zona acessível com as portas *i..k* fechadas, de preferência na zona nova depois da porta *i−1* (sequência) e, na estratégia `MaxDetour`, entre as células mais afastadas do caminho. A solubilidade fica garantida por construção.
- `KeyDoorSolver` — agente que faz BFS no espaço de estados (célula, chaves apanhadas) e encontra o percurso mais curto que apanha as chaves; usado para validar e para medir o **desvio** imposto pelas chaves.
- Níveis: Fácil 0, Médio 1, Difícil 2, Expert 3 portas. No jogo, a chave abre a porta da mesma cor; o registo do jogador inclui chaves apanhadas e tentativas de passar portas trancadas.

**Guardas / NPCs — R10** (`Npcs/Guards.cs`):
- Máquina de estados finita: **Patrulha** (rota de ida e volta) → **Perseguição** (vê o jogador) → **Busca** (perdeu-o de vista, anda ao acaso) → **Regresso** (A\* até à rota) → Patrulha.
- Perceção por linha de visão ao longo de corredores retos (alcance 6); perseguição e regresso com A\* recalculado a cada passo.
- Os guardas não têm chaves: só atravessam portas que o jogador já abriu (e não veem através de portas fechadas).
- `GuardPlacer` coloca as rotas longe da entrada e umas das outras (ponto mais distante com aleatoriedade), sem atravessar portas.
- No jogo, ser apanhado termina a tentativa; o registo inclui quantas vezes o jogador foi visto e se foi apanhado. Níveis: Fácil 0, Médio 1, Difícil 2, Expert 3 guardas.
- Experiência: um jogador-robô segue o caminho ótimo sem reagir aos guardas, para comparar o "perigo" de cada tipo de labirinto com os mesmos guardas.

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

## Estrutura do repositório

```
Assets/
  Scripts/
    Core/                      MazeGrid, interfaces, Union-Find, heap
    Generation/Constructive/   Backtracker, Prim, Kruskal, Recursive Division
    Generation/SearchBased/    Algoritmo Genético e funções de fitness
    Solving/                   BFS, DFS, Dijkstra, A*
    Metrics/                   Métricas, diversidade, estatística, dados do jogador
    Difficulty/                Perfis de dificuldade e dificuldade adaptativa
    Puzzles/                   Portas e chaves (gerador, solver, métricas)
    Npcs/                      Guardas: máquina de estados, A*, visão, colocação, simulação
    Playtesting/               Sessões de teste: plano contrabalançado, questionários, registos
    Experiments/               ExperimentRunner (CSV)
    Visualization/             MazeView (chão texturado + paredes numa única mesh)
    Gameplay/                  PlayerController, GuardController
    UI/                        MazeApp (painel IMGUI) e MazeApp.Playtest (interface das sessões)
    Editor/                    Janela Tools ▸ Maze PCG ▸ Experiências
  Tests/EditMode/              Testes NUnit
  Scenes/MazeScene.unity
Experiments/
  analyze.py                   Tabelas e gráficos a partir dos CSV
  analyze_playtests.py         Análise dos testes com jogadores
  results/                     CSVs exportados pelas experiências (+ plots/)
  playtests/                   Tentativas e questionários dos jogadores (+ analysis/)
docs/
  enunciado-...pdf             Enunciado do trabalho
  playtests/PROTOCOLO.md       Protocolo dos testes com jogadores
  relatorio/RELATORIO.md       Relatório (fonte em Markdown)
  relatorio/RELATORIO.pdf      Relatório em PDF (formato académico)
  relatorio/figuras/           Figuras próprias do relatório (make_figures.py)
  relatorio/pdf/               Template, estilo e script de geração do PDF
```

## Como abrir o projeto no Unity

1. Clonar o repositório.
2. No **Unity Hub** → **Add** → **Add project from disk** → selecionar a pasta do repositório.
3. Usar a versão do Unity da equipa: **Unity 6.6 (6000.6.11f1)**. Todos os membros devem usar a mesma versão. Na primeira abertura o Unity cria `ProjectSettings/` e `Packages/` — **devem ser commitados**.
4. Em *Edit → Project Settings → Editor* confirmar **Version Control: Visible Meta Files** e **Asset Serialization: Force Text**.

> As pastas `Library/`, `Temp/`, `Logs/` e `UserSettings/` são geradas localmente e estão no `.gitignore`.

## Relatório

O relatório segue a estrutura sugerida no enunciado e está em [`docs/relatorio/RELATORIO.pdf`](docs/relatorio/RELATORIO.pdf)
(fonte em [`docs/relatorio/RELATORIO.md`](docs/relatorio/RELATORIO.md)). Os dados da capa (instituição, curso, docente e
autores) estão no bloco YAML no início do `RELATORIO.md`.

Para gerar de novo o PDF depois de alterar o texto (requer pandoc ≥ 3, Node com Playwright, poppler e Python com
`beautifulsoup4`, `pypdf` e `reportlab`):

```bash
bash docs/relatorio/pdf/build.sh
```

O script numera figuras, tabelas e equações, resolve as referências cruzadas (`@fig:…`, `@tbl:…`, `@eq:…`) e preenche o
índice e as listas de figuras e de tabelas com os números de página.
