# Relatório — Geração Procedural de Labirintos

*Inteligência Artificial para Jogos — 2026*

## 1. Introduction
Problema, motivação e objetivos.

## 2. Background and Related Work
PCG, geração de labirintos e algoritmos de pesquisa.

## 3. System Design
Arquitetura, representação do labirinto e decisões técnicas.

## 4. Maze Generation Algorithms
Implementação dos algoritmos construtivos e Search-Based PCG. Explicar como funcionam e justificar as escolhas.

## 5. Maze Solving Algorithms
BFS, A\* e outros algoritmos selecionados.

## 6. Difficulty and Fitness Modeling
Funções de dificuldade e de fitness.

## 7. Experimental Evaluation

> **Rascunho** gerado a partir de `Experiments/results` (execução no Unity 6.6). Os números completos estão em
> `Experiments/results/plots/tabelas_*.md` e os gráficos em `Experiments/results/plots/`. Rever, cortar e reescrever
> pelas vossas palavras antes da entrega.

### 7.1 Protocolo

- **Algoritmos:** 4 construtivos (Recursive Backtracker, Prim, Kruskal, Recursive Division) e o Algoritmo Genético com
  3 funções de fitness (SolutionLength, Complexity, Engagement), ou seja 7 variantes.
- **Dimensões:** 10×10, 20×20 e 30×30. **Seeds:** 30 por configuração (1000–1029), num total de 630 labirintos.
- **Entrada e saída:** cantos opostos, sem *braiding*. Todos os labirintos testados são, portanto, perfeitos (sem ciclos).
- **GA:** população 40, até 80 gerações, torneio 3, crossover de 2 pontos (0,9), mutação gaussiana (0,02/gene, σ = 0,25),
  elitismo 2 e paragem após 30 gerações sem melhoria.
- **Solvers:** BFS, DFS, Dijkstra e A\* (Manhattan), aplicados a cada labirinto.
- **Portas e chaves (R09):** em cada um dos 630 labirintos são colocadas 2 portas com a estratégia `MaxDetour` (chaves
  longe do caminho), e o `KeyDoorSolver` encontra o percurso mais curto que apanha as chaves.
- **Guardas (R10):** nos mesmos labirintos, sem portas, são colocados 2 guardas. Um jogador-robô segue o caminho ótimo
  sem reagir aos guardas e dá 2 passos por cada passo de um guarda.
- Antes das medições há uma execução de aquecimento (JIT). Os geradores são determinísticos por seed: a mesma execução
  fora do Unity (.NET 8) produziu exatamente os mesmos labirintos e métricas, mudando só os tempos.

### 7.2 Geração: tempo e taxa de sucesso

| Algoritmo (30×30) | Tempo de geração (ms) |
|---|---|
| Recursive Division | 0,07 ± 0,01 |
| Randomized Kruskal | 0,15 ± 0,01 |
| Recursive Backtracker | 0,17 ± 0,01 |
| Randomized Prim | 0,30 ± 0,60 |
| GA [Engagement] | 1 330 ± 21 |
| GA [Complexity] | 1 340 ± 20 |
| GA [SolutionLength] | 1 360 ± 38 |

- **Taxa de sucesso de 100 % em todos os algoritmos.** Nos construtivos isto decorre de produzirem árvores de cobertura.
  No GA decorre da representação: o genoma são pesos das paredes e a descodificação é um Kruskal por esses pesos, por
  isso qualquer genoma dá um labirinto ligado, sem reparação nem penalização.
- O GA é cerca de 4 ordens de grandeza mais lento: cada labirinto custa até 40 × 80 = 3 200 avaliações, cada uma com uma
  ordenação de ~1 700 pesos e um BFS. Mesmo assim, cerca de 1,3 s é aceitável para gerar níveis fora do jogo, mas não
  para regenerar o labirinto durante o jogo.
- O desvio-padrão grande do Prim (0,30 ± 0,60) vem de picos isolados (garbage collector).
- Os tempos absolutos dependem do estado da máquina. Numa execução anterior, com as mesmas seeds, o GA demorou
  2,2–2,8 s e a ordem dos construtivos era outra, enquanto as métricas estruturais e os nós explorados foram
  exatamente iguais. Por isso só as comparações relativas do tempo são fiáveis, e para comparar algoritmos os nós
  explorados são melhores do que o tempo.

### 7.3 Estrutura dos labirintos

| 30×30 | Solução / células | Rácio de becos | Fator de ramificação | Decisões no caminho | Prof. média dos becos | Tortuosidade | Dificuldade |
|---|---|---|---|---|---|---|---|
| Recursive Backtracker | 0,27 ± 0,085 | 0,10 | 1,11 | 22 ± 9 | 2,48 | 4,1 | 0,50 |
| Randomized Prim | 0,075 ± 0,008 | 0,35 | 1,53 | 43 ± 5 | 1,59 | 1,15 | 0,66 |
| Randomized Kruskal | 0,105 ± 0,018 | 0,30 | 1,43 | 49 ± 9 | 1,73 | 1,6 | 0,67 |
| Recursive Division | 0,13 ± 0,032 | 0,27 | 1,37 | 52 ± 13 | 1,88 | 2,05 | 0,67 |
| GA [SolutionLength] | 0,34 ± 0,015 | 0,29 | 1,41 | 133 ± 10 | 1,66 | 5,2 | 0,78 |
| GA [Complexity] | 0,33 ± 0,017 | 0,30 | 1,43 | 139 ± 8 | 1,61 | 5,1 | 0,78 |
| GA [Engagement] | 0,29 ± 0,030 | 0,26 | 1,35 | 114 ± 13 | 2,05 | 4,5 | 0,75 |

**Análise de expressividade** (`expressive_range.png`: rácio de becos × comprimento relativo da solução, um ponto por labirinto):

- Cada gerador ocupa uma região própria do espaço e quase não há sobreposição entre famílias.
- O **Recursive Backtracker** forma uma faixa vertical estreita (≈ 10 % de becos) com grande variação no comprimento da
  solução. Gera corredores longos e sinuosos, com poucas bifurcações, mas com becos mais profundos.
- O **Prim** fica no canto oposto: muitos becos curtos (35 %) e solução quase em linha reta (tortuosidade 1,15). É um
  labirinto "de arbustos": muitas escolhas locais, mas o caminho principal é direto.
- O **Kruskal** e a **Recursive Division** ficam entre os dois. A Recursive Division tem soluções mais tortuosas, por
  causa das paredes longas com uma única abertura.
- O **GA** ocupa uma região que nenhum construtivo alcança: soluções longas e muitos becos ao mesmo tempo, com variância
  baixa (desvio-padrão do comprimento relativo da solução ≈ 0,015, contra 0,085 no Backtracker). A pesquisa dá
  **controlo**, mas reduz a **variedade** dentro de cada objetivo.

**Comparação das funções de fitness:**

- *SolutionLength* tem o maior efeito em 10×10 (0,68 das células no caminho, contra 0,36 no Backtracker). Em 30×30 a
  vantagem cai para 0,34 contra 0,27.
- *Complexity* atinge fitness ≈ 1,0 em 10×10 (paragem antecipada por volta da geração 50).
- Em 20×20 e 30×30 nenhuma variante convergiu dentro das 80 gerações: o melhor indivíduo ainda estava a melhorar
  (`ga_convergence.png`). Com mais genes (1 740 em 30×30) seriam precisas mais gerações ou uma população maior. É um
  compromisso direto entre qualidade e tempo de geração.
- *Engagement* produz os becos mais profundos em 10×10 (3,6). Em 30×30 fica abaixo do Backtracker (2,05 contra 2,48).
  Ou seja, o GA não consegue chegar a uma estrutura com corredores longos partindo de árvores aleatórias, porque a
  representação por pesos favorece texturas tipo Kruskal.
- Nenhuma fitness premeia ciclos e o GA quase nunca os criou (0,03 ciclos em média num só caso). O limiar de ciclos só é
  útil com uma fitness que os peça (*TargetDifficulty* nos níveis Fácil/Médio).

**Pontuação de dificuldade:** o GA obtém as pontuações mais altas (0,75–0,78) e o Backtracker as mais baixas (0,50 em
30×30), porque a fórmula valoriza decisões e becos. No entanto, a intuição diz que o Backtracker, com corredores longos
e becos profundos, pode ser *mais* difícil para um humano. Esta divergência deve ser validada com os testes com
jogadores (capítulo 8) e é um bom ponto para a discussão sobre os pesos da fórmula.

**Diversidade:** a distância de Hamming média entre pares é ≈ 0,47–0,50 para todos os algoritmos. Duas árvores de
cobertura aleatórias da mesma grelha diferem sempre em cerca de metade das paredes, por isso esta métrica não
distingue os geradores. A diversidade estrutural vê-se melhor no espaço das métricas (dispersão no expressive range e
desvio-padrão das métricas), onde o GA é claramente o menos diverso.

### 7.4 Resolução

| 30×30 (todos os geradores) | Nós explorados | Fração explorada | Fronteira máx. | Tempo (ms) | Ótimo |
|---|---|---|---|---|---|
| BFS | 798 ± 140 | 0,89 | 17 ± 9 | 0,04 | 100 % |
| DFS | 434 ± 160 | 0,48 | 56 ± 27 | 0,02 | 100 %\* |
| Dijkstra | 798 ± 140 | 0,89 | 17 ± 9 | 0,08 | 100 % |
| A\* | 645 ± 260 | 0,72 | 22 ± 13 | 0,085 | 100 % |

\* Em labirintos perfeitos só existe um caminho, por isso qualquer pesquisa completa o encontra. O DFS deixa de ser
ótimo quando há ciclos (*braiding*); fica como experiência a acrescentar.

- **BFS e Dijkstra** expandem exatamente os mesmos nós (custos uniformes). O Dijkstra é ~2× mais lento por causa da
  fila de prioridade (O(log n) por operação, contra O(1) da fila FIFO).
- **A\*** explora em média menos 19 % dos nós do que o BFS, mas cada expansão custa mais (heap e cálculo da heurística),
  por isso o tempo total não melhora a estas dimensões.
- **A eficácia do A\* depende fortemente do gerador** (30×30):

  | Gerador | Nós explorados (BFS) | Nós explorados (A\*) (% do BFS) | Tortuosidade |
  |---|---|---|---|
  | Prim | 761 | **219** (29 %) | 1,15 |
  | Kruskal | 775 | 501 (65 %) | 1,6 |
  | Recursive Backtracker | 656 | 612 (93 %) | 4,1 |
  | GA [Complexity] | 896 | **879** (98 %) | 5,1 |

  A heurística de Manhattan só ajuda quando o caminho real se parece com a linha reta (tortuosidade baixa). Nos
  labirintos do GA, otimizados para soluções longas e sinuosas, a heurística é sistematicamente enganadora e o A\*
  degenera num BFS mais caro.
- **Memória:** o DFS explora menos nós, mas tem a maior fronteira (56, contra 17 do BFS). Num labirinto em árvore a
  fronteira do BFS fica estreita (os corredores limitam a largura de cada camada), enquanto o DFS acumula na pilha os
  irmãos de todas as interseções que atravessa.
- Todos os tempos ficam abaixo de 1 ms. A estas dimensões a escolha do solver não tem impacto no jogo, mas o número de
  nós explorados mostra bem o comportamento de cada algoritmo.

### 7.5 Portas e chaves (R09)

| 30×30 | Passos sem chaves | Passos com chaves | Desvio (passos) | Passos com / sem chaves | Estados explorados |
|---|---|---|---|---|---|
| Recursive Backtracker | 238 ± 76 | 562 ± 150 | 323 ± 160 | 2,56 ± 1,0 | 1 360 ± 350 |
| Randomized Prim | 67 ± 7 | 156 ± 25 | 89 ± 24 | 2,35 ± 0,39 | 1 570 ± 390 |
| Randomized Kruskal | 93 ± 17 | 207 ± 32 | 114 ± 33 | 2,28 ± 0,49 | 1 580 ± 250 |
| Recursive Division | 119 ± 29 | 258 ± 67 | 140 ± 67 | 2,26 ± 0,76 | 1 550 ± 420 |
| GA [SolutionLength] | 304 ± 13 | 350 ± 16 | 46 ± 11 | 1,15 ± 0,04 | 1 700 ± 140 |
| GA [Complexity] | 297 ± 15 | 340 ± 19 | 43 ± 17 | 1,15 ± 0,06 | 1 740 ± 150 |
| GA [Engagement] | 262 ± 27 | 315 ± 20 | 52 ± 18 | 1,21 ± 0,10 | 1 710 ± 130 |

- **Os 630 puzzles são todos solúveis** e foram sempre colocadas as 2 portas pedidas. Isto confirma a garantia por
  construção: as portas ficam em pontes do caminho de solução e cada chave fica na zona alcançável antes da sua porta.
- **Nos construtivos, as chaves mais do que duplicam o percurso** (2,3–2,6×). **No GA o efeito é pequeno**
  (1,15–1,21×). A razão é estrutural: a solução do GA já percorre cerca de um terço das células, por isso não sobra
  nenhuma zona longe do caminho onde esconder uma chave. A correlação de Spearman entre o rácio do desvio e o
  comprimento relativo da solução é forte e negativa em todas as dimensões (ρ = −0,77 a −0,84).
- **O Backtracker produz os maiores desvios absolutos** (323 passos em 30×30, contra 43–52 no GA). Os ramos sem saída
  são longos, e a estratégia `MaxDetour` põe a chave no fundo de um deles. O desvio aumenta com a profundidade média
  dos becos (ρ = 0,43 a 0,54).
- **Custo computacional:** o `KeyDoorSolver` explora cerca de 44 % do espaço de estados (células × 2² combinações de
  chaves), em todas as dimensões. Em 30×30 resolve em 0,2–0,3 ms, e a colocação das portas demora ~5 ms. O espaço
  cresce com 2^k, mas com poucas portas o custo é desprezável.
- **Implicação para o design:** portas e chaves são uma forma barata de alongar e complicar os labirintos construtivos,
  sobretudo os do Backtracker. Nos labirintos do GA, que já são longos e sinuosos, quase não acrescentam percurso; aí
  servem sobretudo para obrigar o jogador a seguir uma ordem.

### 7.6 Guardas (R10)

| 30×30 | Passos do robô | Taxa de captura | Vezes visto | Distância mínima a um guarda |
|---|---|---|---|---|
| Recursive Backtracker | 238 ± 76 | 27 % | 0,23 ± 0,43 | 2,6 ± 2,7 |
| Randomized Prim | 67 ± 7 | 17 % | 0,20 ± 0,41 | 5,3 ± 4,7 |
| Randomized Kruskal | 93 ± 17 | 20 % | 0,13 ± 0,35 | 3,7 ± 3,4 |
| Recursive Division | 119 ± 29 | 27 % | 0,20 ± 0,41 | 3,0 ± 3,0 |
| GA [SolutionLength] | 304 ± 13 | 93 % | 0,67 ± 0,61 | 0,1 ± 0,4 |
| GA [Complexity] | 297 ± 15 | 90 % | 0,67 ± 0,55 | 0,17 ± 0,53 |
| GA [Engagement] | 262 ± 27 | 83 % | 0,67 ± 0,55 | 0,4 ± 1,0 |

A experiência mede quanto do caminho ótimo fica exposto às patrulhas. O robô não foge dos guardas, por isso o
resultado é o perigo para um jogador que ignora a ameaça, e não o de um jogador real.

- **Os mesmos 2 guardas são muito mais perigosos nos labirintos do GA:** a taxa de captura é de 83–93 % em 30×30,
  contra 17–27 % nos construtivos. Em 10×10 a diferença é menor (93–100 % contra 57–77 %).
- **Nos construtivos a captura desce com a dimensão** (66 % → 34 % → 23 % em média), porque o número de guardas é
  fixo e a densidade de guardas cai. No GA mantém-se alta (97 % → 96 % → 89 %), porque o comprimento da solução cresce
  com a área do labirinto. Dentro de cada dimensão, ser apanhado correlaciona com o comprimento do percurso
  (ρ = 0,41 a 0,61).
- **O comprimento do percurso não explica tudo.** Em 30×30 o Backtracker e o GA [Engagement] têm soluções de
  comprimento relativo parecido (0,27 e 0,29), mas taxas de captura de 27 % e 83 %. Uma explicação possível é o
  número de decisões no caminho: 22 no Backtracker e 114 no GA. No Backtracker, as zonas laterais onde os guardas
  patrulham ligam-se ao caminho por poucas interseções; no GA, o caminho toca em quase todas. É só uma hipótese:
  dentro dos construtivos as correlações com a estrutura são fracas (ρ ≈ 0,1). Confirmá-la exigiria medir
  diretamente a sobreposição entre as rotas dos guardas e o caminho.
- **32 % das capturas acontecem sem o guarda ter visto o jogador.** São encontros em esquinas e interseções, porque a
  visão só funciona ao longo de corredores retos. Em 12 % das tentativas sem captura o robô foi visto, mas escapou,
  porque é 2× mais rápido. A perseguição tem, portanto, um papel menor do que a patrulha.
- **Implicação para o design:** o número de guardas não deve ser fixo por nível. Deve depender do gerador e do
  comprimento da solução (por exemplo, guardas por célula do caminho), senão o mesmo nível fica muito mais difícil
  com o GA.

### 7.7 Limitações

- As experiências usaram só labirintos perfeitos. Falta repetir com *braid* > 0 para comparar solvers com caminhos
  alternativos (onde o DFS deixa de ser ótimo).
- A experiência dos guardas usa um robô que não reage ao perigo. Um agente que evita guardas (por exemplo, A\* com
  custo extra perto das patrulhas) daria uma medida de dificuldade mais próxima de um jogador real.
- A pontuação de dificuldade só usa a estrutura do labirinto e ignora as portas e os guardas. As secções 7.5 e 7.6
  mostram que o efeito destas mecânicas depende muito do gerador, por isso a pontuação devia incluir o desvio imposto
  pelas chaves e a exposição às patrulhas.
- O orçamento do GA (40 × 80) é insuficiente para 30×30. Seria útil um estudo de sensibilidade à população e ao número
  de gerações.
- Os pesos da pontuação de dificuldade e das funções de fitness foram definidos à mão. Devem ser calibrados com os
  dados dos jogadores.

## 8. Gameplay and User Evaluation

### 8.1 Objetivos

Os testes com jogadores verificam se as medidas estruturais e o modelo de dificuldade correspondem à experiência real
de navegação. As questões são quatro:
- **Q1:** A dificuldade percebida acompanha os níveis e a pontuação de dificuldade?
- **Q2:** Os jogadores distinguem os geradores?
- **Q3:** As medidas objetivas de navegação acompanham a perceção?
- **Q4:** As portas, os guardas e a dificuldade adaptativa melhoram a experiência?

O protocolo completo está em [`docs/playtests/PROTOCOLO.md`](../playtests/PROTOCOLO.md).

### 8.2 Método

- **Desenho:** intra-sujeitos. Cada participante joga um labirinto de treino e depois três blocos:
  - **A:** 4 geradores em 20×20, sem portas nem guardas.
  - **B:** os níveis Fácil, Médio e Difícil.
  - **C:** 3 labirintos com dificuldade adaptativa.
- **Contrabalançamento:** dentro dos blocos A e B, a ordem segue quadrados latinos de Williams indexados pelo número do
  participante. Ficam equilibradas a posição e o efeito de transporte de 1.ª ordem.
- **Seeds:** variam com o participante, para que as conclusões digam respeito ao gerador e não a um labirinto concreto.
- **Tentativas:** uma por labirinto, com um limite de 5 minutos. Ser apanhado por um guarda termina a tentativa.
- **Medidas objetivas:** registadas automaticamente: tempo, movimentos, eficiência (passos ótimos / passos dados),
  entradas em becos, recuos, chaves e portas trancadas, vezes visto por um guarda.
- **Medidas subjetivas:** depois de cada labirinto, 5 perguntas de Likert de 1 a 5 (dificuldade, gosto, sentir-se
  perdido, frustração, vontade de repetir). No fim, um questionário com a experiência prévia, a opinião sobre as
  mecânicas e o labirinto preferido.
- **Execução:** a aplicação conduz a sessão e esconde os nomes dos geradores e as métricas.
- **Análise:** descritiva (médias ± desvio-padrão, correlações de Spearman), feita com
  `Experiments/analyze_playtests.py`.

### 8.3 Participantes

*A preencher depois das sessões:* número de participantes, datas e experiência prévia em jogos e puzzles (questionário
final).

### 8.4 Resultados

*A preencher com as tabelas e os gráficos gerados por `analyze_playtests.py` em `Experiments/playtests/analysis/`:*
- Resumo por condição (`tabelas_playtests.md`).
- **Q1:** ordenação dos níveis e correlação entre a dificuldade percebida e a pontuação de dificuldade
  (`pt_perceived_vs_score.png`).
- **Q2:** comparação dos geradores (`pt_blocks.png`) e labirinto preferido.
- **Q3:** correlações entre a perceção e as medidas objetivas.
- **Q4:** questionário final e evolução do bloco adaptativo (`pt_adaptive.png`).

### 8.5 Limitações

- A amostra é pequena e de conveniência.
- A vista de cima mostra o labirinto inteiro, por isso a dificuldade depende do planeamento e não da memória espacial.
- A ordem dos blocos é fixa.
- O bloco B varia vários fatores ao mesmo tempo.
- Cada conceito é medido com uma só pergunta.
- O investigador está presente durante o jogo.

A secção 9 do protocolo discute estes pontos.

## 9. Discussion
Discussão dos resultados, vantagens e limitações de cada algoritmo.

## 10. Conclusion and Future Work
Conclusões e melhorias futuras.
