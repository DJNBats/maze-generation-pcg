# Maze Generation — Geração Procedural de Labirintos em Unity

Trabalho prático da disciplina de **Inteligência Artificial para Jogos** (tema *Generating Content*, 2026).

O objetivo é desenvolver em **Unity / C#** um sistema que gera labirintos com métodos de **PCG construtivos** e **baseados em pesquisa**, resolve-os com **agentes de pesquisa** (BFS, A\*, Dijkstra), modela a **dificuldade** e compara experimentalmente os algoritmos.

O enunciado completo está em [`docs/enunciado-Generating_Content-2026.pdf`](docs/enunciado-Generating_Content-2026.pdf).

## Requisitos

| ID  | Requisito | Prioridade | Estado |
|-----|-----------|------------|:------:|
| R01 | Implementar pelo menos dois algoritmos de geração procedural: um construtivo e um baseado em pesquisa | Obrigatório | ☐ |
| R02 | Gerar labirintos de diferentes dimensões (10×10, 20×20, 30×30, …) | Obrigatório | ☐ |
| R03 | Garantir a existência de um caminho entre a entrada e a saída | Obrigatório | ☐ |
| R04 | Implementar pelo menos dois algoritmos de resolução (BFS e A\*) | Obrigatório | ☐ |
| R05 | Definir métricas para avaliar a complexidade dos labirintos | Obrigatório | ☐ |
| R06 | Comparar o desempenho dos algoritmos através de experiências | Obrigatório | ☐ |
| R07 | Implementar uma função de fitness para o algoritmo baseado em pesquisa | Obrigatório | ☐ |
| R08 | Desenvolver uma interface gráfica em Unity para visualizar os resultados | Obrigatório | ☐ |
| R09 | Implementar obstáculos, portas ou chaves | Extensão | ☐ |
| R10 | Desenvolver agentes inteligentes (NPCs) | Extensão | ☐ |
| R11 | Implementar dificuldade adaptativa | Extensão | ☐ |
| R12 | Realizar testes com jogadores e recolher feedback | Extensão avançada | ☐ |

## Algoritmos planeados

**Geração (PCG)**
- Construtivos: Recursive Backtracking (DFS), Randomized Prim, *(opcional)* Kruskal, Recursive Division
- Baseados em pesquisa: Algoritmo Genético com função de fitness, *(opcional)* Simulated Annealing, Ant Colony Optimization

**Resolução**
- Breadth-First Search (BFS)
- A\* (heurística de Manhattan)
- Dijkstra

## Métricas

- **Labirinto:** comprimento da solução, rácio de becos sem saída, fator de ramificação, nº de interseções, caminhos alternativos, nº de decisões até à saída, diversidade
- **Geração:** tempo de geração, taxa de sucesso
- **Resolução:** nós explorados, comprimento do caminho, tempo de execução, iterações, memória (tamanho máximo da fronteira)
- **Experiências:** ≥ 30 labirintos por algoritmo com seeds diferentes → média, desvio-padrão, gráficos e distribuições

## Estrutura do repositório

```
Assets/
  Scripts/
    Core/                      MazeGrid (representação) e interfaces IMazeGenerator / IMazeSolver
    Generation/Constructive/   DFS, Prim, Kruskal, Recursive Division
    Generation/SearchBased/    Algoritmo Genético, fitness, ...
    Solving/                   BFS, A*, Dijkstra
    Metrics/                   Cálculo das métricas de complexidade e desempenho
    Difficulty/                Níveis de dificuldade e dificuldade adaptativa
    Gameplay/                  Jogador, NPCs, chaves/portas, minimapa
    UI/                        Interface de visualização e dashboard de estatísticas
  Scenes/  Prefabs/  Materials/
Experiments/results/           CSVs exportados pelas experiências
docs/
  enunciado-...pdf             Enunciado do trabalho
  relatorio/                   Esqueleto do relatório
```

## Como abrir o projeto no Unity

1. Clonar o repositório.
2. No **Unity Hub** → **Add** → **Add project from disk** → selecionar a pasta do repositório.
3. Usar a versão do Unity da equipa: **Unity 6.6 (6000.6.11f1)**. Todos os membros devem usar a mesma versão. Na primeira abertura o Unity cria `ProjectSettings/` e `Packages/` — **devem ser commitados**.
4. Em *Edit → Project Settings → Editor* confirmar **Version Control: Visible Meta Files** e **Asset Serialization: Force Text**.

> As pastas `Library/`, `Temp/`, `Logs/` e `UserSettings/` são geradas localmente e estão no `.gitignore`.

## Relatório

O esqueleto do relatório, com a estrutura sugerida no enunciado, está em [`docs/relatorio/RELATORIO.md`](docs/relatorio/RELATORIO.md).
