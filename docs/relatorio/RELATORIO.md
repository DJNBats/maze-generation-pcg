---
title: "Geração Procedural de Labirintos: Abordagens Construtivas e Baseadas em Pesquisa"
subtitle: "Relatório do Trabalho Prático «Generating Content — Maze Generation»"
instituicao: "[Instituição]"
escola: "[Faculdade / Departamento]"
curso: "[Curso]"
unidade: "Inteligência Artificial para Jogos"
anoletivo: "2026/2027"
docente: "[Nome do docente]"
autores:
  - nome: "[Nome do estudante]"
    numero: "[número]"
local: "[Cidade]"
data: "dezembro de 2026"
lang: pt-PT
---

<!--
Versão académica do relatório. O PDF é gerado com docs/relatorio/pdf/build.sh.
Convenções usadas no texto (resolvidas na geração do PDF):
  @fig:id, @tbl:id, @eq:id  -> número da figura, tabela ou equação;
  "Table: legenda {#tbl:id}" -> legenda e identificador da tabela;
  $$ ... $$ {#eq:id}          -> equação numerada.
Os dados da capa (instituição, curso, docente, autores, local) estão no bloco YAML acima.
-->

# Resumo {.unnumbered .pre}

A geração procedimental de conteúdo (*Procedural Content Generation*, PCG) permite criar níveis de jogo de forma
algorítmica, mas levanta dois problemas centrais: como controlar as propriedades do conteúdo gerado e como avaliar a
sua qualidade. Este trabalho estuda esses problemas no domínio dos labirintos em grelha, através de um sistema,
desenvolvido em Unity/C#, que gera, resolve e avalia labirintos. Foram implementados quatro geradores construtivos
(*Recursive Backtracker*, Prim e Kruskal aleatórios e *Recursive Division*) e um algoritmo genético com uma
representação indireta, na qual cada genoma é descodificado, através do algoritmo de Kruskal, num labirinto
necessariamente válido; a pesquisa é guiada por quatro funções de *fitness*. Os labirintos são resolvidos por BFS, DFS,
Dijkstra e A\* e caracterizados por um conjunto de métricas estruturais, agregadas numa pontuação de dificuldade que
suporta quatro níveis fixos e um mecanismo de dificuldade adaptativa. Como extensões, foram implementados puzzles de
portas e chaves com solubilidade garantida e guardas controlados por uma máquina de estados finita. A avaliação
experimental, com 630 labirintos (7 variantes × 3 dimensões × 30 sementes), mostra que os geradores construtivos são
muito rápidos (menos de 0,2 ms em 30×30), mas têm vieses estruturais fixos, enquanto o algoritmo genético alcança
regiões do espaço de labirintos inacessíveis aos construtivos, a um custo temporal cerca de quatro ordens de grandeza
superior e com menor diversidade. A eficácia do A\* depende da tortuosidade do labirinto (entre 29 % e 98 % dos nós
explorados pelo BFS) e o efeito das portas e dos guardas depende fortemente do gerador. Um estudo piloto com dois
participantes sugere que a dificuldade percebida acompanha os níveis definidos, mas que, entre geradores, segue o
comprimento da solução mais do que a pontuação de dificuldade.

**Palavras-chave:** geração procedimental de conteúdo; geração de labirintos; algoritmos genéticos; algoritmos de
pesquisa; modelação de dificuldade; dificuldade adaptativa.

# Abstract {.unnumbered .pre lang="en"}

Procedural content generation (PCG) allows game levels to be created algorithmically, but raises two central
problems: how to control the properties of the generated content and how to evaluate its quality. This work studies
these problems in the domain of grid mazes, through a system, developed in Unity/C#, that generates, solves and
evaluates mazes. Four constructive generators were implemented (Recursive Backtracker, randomized Prim and Kruskal,
and Recursive Division), together with a genetic algorithm that uses an indirect representation in which every genome
is decoded, through Kruskal's algorithm, into a necessarily valid maze; the search is guided by four fitness
functions. Mazes are solved by BFS, DFS, Dijkstra and A\* and characterized by a set of structural metrics, aggregated
into a difficulty score that supports four fixed levels and an adaptive difficulty mechanism. As extensions, lock-and-key
puzzles with guaranteed solvability and guards controlled by a finite state machine were implemented. The experimental
evaluation, with 630 mazes (7 variants × 3 sizes × 30 seeds), shows that constructive generators are very fast (under
0.2 ms for 30×30) but have fixed structural biases, while the genetic algorithm reaches regions of the maze space that
no constructive generator reaches, at a time cost about four orders of magnitude higher and with lower diversity. The
effectiveness of A\* depends on the tortuosity of the maze (between 29 % and 98 % of the nodes explored by BFS), and
the effect of doors and guards depends strongly on the generator. A pilot study with two participants suggests that
perceived difficulty follows the defined levels but that, across generators, it follows solution length more than the
difficulty score.

**Keywords:** procedural content generation; maze generation; genetic algorithms; search algorithms; difficulty
modeling; adaptive difficulty.

# Lista de siglas e acrónimos {.unnumbered .pre .siglas}

| Sigla | Significado |
|---|---|
| A\* | algoritmo de pesquisa informada A-estrela |
| AG | algoritmo genético |
| BFS | pesquisa em largura (*Breadth-First Search*) |
| CSV | valores separados por vírgulas (*Comma-Separated Values*) |
| DDA | ajuste dinâmico de dificuldade (*Dynamic Difficulty Adjustment*) |
| DFS | pesquisa em profundidade (*Depth-First Search*) |
| FIFO | primeiro a entrar, primeiro a sair (*First In, First Out*) |
| FSM | máquina de estados finita (*Finite State Machine*) |
| IMGUI | interface gráfica em modo imediato (*Immediate Mode GUI*) do Unity |
| NPC | personagem não jogável (*Non-Player Character*) |
| PCG | geração procedimental de conteúdo (*Procedural Content Generation*) |
| SBPCG | geração procedimental de conteúdo baseada em pesquisa (*Search-Based PCG*) |

# 1. Introdução

## 1.1 Problema e motivação

A geração procedimental de conteúdo (*Procedural Content Generation*, PCG) consiste na criação algorítmica de conteúdo
de jogo — níveis, mapas, missões ou objetos — com pouca ou nenhuma intervenção humana (Shaker et al., 2016). Permite
produzir uma variedade praticamente ilimitada de conteúdo, adaptá-lo a cada jogador e reduzir o custo de produção, mas
levanta duas questões de difícil resposta: **como controlar** as propriedades do que é gerado e **como avaliar** se o
resultado é adequado.

Os labirintos constituem um caso de estudo clássico para estas questões. São simples de representar, existem dezenas
de algoritmos para os gerar e as suas propriedades (comprimento do caminho, becos sem saída, bifurcações) podem ser
medidas com exatidão. Simultaneamente, surgem em muitos géneros de jogos, dos *roguelikes* aos jogos de aventura e de
*puzzle*, e a forma como um labirinto é gerado altera de modo significativo a experiência de quem o percorre: um
labirinto com corredores longos e poucas ramificações é jogado de forma diferente de um labirinto com muitas escolhas
curtas.

## 1.2 Objetivos

O objetivo do trabalho é desenvolver, em Unity/C#, um sistema que gere, resolva e avalie labirintos, e comparar
experimentalmente diferentes abordagens de geração e de resolução. Os objetivos específicos são:

1. implementar geradores **construtivos** e um gerador **baseado em pesquisa** e analisar as diferenças entre os
   labirintos que produzem;
2. garantir a existência de solução em todos os labirintos e gerá-los em várias dimensões;
3. implementar agentes que resolvam os labirintos (BFS, A\* e outros) e comparar o seu desempenho;
4. definir **métricas** da estrutura dos labirintos, uma **pontuação de dificuldade** e **funções de *fitness*** que
   guiem a pesquisa;
5. avaliar os geradores e os algoritmos de resolução através de experiências controladas, com 30 sementes por
   configuração;
6. acrescentar mecânicas de jogo — portas e chaves, guardas (NPC) e dificuldade adaptativa — e estudar a sua interação
   com a estrutura dos labirintos;
7. testar o jogo com jogadores, para verificar se as medidas estruturais correspondem à experiência real.

## 1.3 Contribuições

As principais contribuições do trabalho são:

- quatro geradores construtivos (*Recursive Backtracker*, Prim, Kruskal e *Recursive Division*) e um algoritmo
  genético com uma representação indireta, na qual qualquer genoma é descodificado num labirinto válido e conexo;
- um conjunto de métricas estruturais calculadas em tempo linear, uma pontuação de dificuldade e quatro funções de
  *fitness*;
- quatro algoritmos de resolução (BFS, DFS, Dijkstra e A\*) instrumentados com as métricas pedidas no enunciado e um
  agente que resolve labirintos com portas e chaves por pesquisa no espaço de estados (célula, chaves);
- um gerador de puzzles de portas e chaves com solubilidade garantida por construção, guardas controlados por uma
  máquina de estados finita com navegação por A\*, e níveis de dificuldade fixos e adaptativos;
- uma avaliação experimental com 630 labirintos (7 variantes × 3 dimensões × 30 sementes), que inclui análise de
  expressividade, comparação dos algoritmos de resolução e o efeito das portas e dos guardas em cada gerador;
- uma ferramenta de testes com jogadores integrada no jogo (sessão guiada, ordem contrabalançada e questionários), o
  respetivo protocolo e um estudo piloto com dois participantes.

## 1.4 Estrutura do relatório

O Capítulo 2 apresenta o enquadramento teórico e o trabalho relacionado. O Capítulo 3 descreve a arquitetura do
sistema e a representação do labirinto. Os Capítulos 4 e 5 descrevem, respetivamente, os algoritmos de geração e de
resolução, e o Capítulo 6 a modelação da dificuldade e as funções de *fitness*. O Capítulo 7 apresenta a avaliação
experimental e o Capítulo 8 o estudo piloto com jogadores. O Capítulo 9 discute os resultados e as limitações do
trabalho, e o Capítulo 10 apresenta as conclusões e propostas de trabalho futuro.

# 2. Enquadramento teórico e trabalho relacionado

## 2.1 Geração procedimental de conteúdo

Yannakakis e Togelius (2018, Cap. 4) organizam os métodos de PCG em várias famílias, das quais duas são relevantes
para este trabalho. Os **métodos construtivos** geram o conteúdo numa única passagem, com regras fixas, sem avaliar o
resultado nem retroceder. São rápidos e previsíveis, pelo que podem ser usados para gerar conteúdo durante o jogo,
mas oferecem apenas um controlo indireto sobre o resultado: o *designer* escolhe o algoritmo e os parâmetros, não as
propriedades finais do conteúdo. Os **métodos baseados em pesquisa** (*search-based PCG*, SBPCG) tratam a geração como
um problema de otimização, no qual um algoritmo de pesquisa — frequentemente evolucionário — percorre o espaço de
conteúdos candidatos guiado por uma função de avaliação (Togelius et al., 2011). As decisões centrais desta abordagem
são a **representação** do conteúdo (direta ou indireta) e a **função de avaliação**. Estes métodos oferecem maior
controlo sobre as propriedades do resultado, mas são consideravelmente mais lentos. Outras famílias, como as
gramáticas, os autómatos celulares, os métodos baseados em ruído ou a aprendizagem automática, ficaram fora do âmbito
deste trabalho.

**Avaliação de geradores.** A apresentação de alguns exemplos não é suficiente para caracterizar um gerador. A
**análise de expressividade** (*expressive range*) proposta por Smith e Whitehead (2010) consiste em gerar um grande
número de artefactos, medir cada um com métricas escolhidas e representar a distribuição resultante, o que revela que
região do espaço de conteúdos o gerador cobre, com que viés e com que variedade. Yannakakis e Togelius (2018,
Sec. 4.6) complementam esta avaliação com abordagens centradas no jogador, como questionários e testes de jogo, que
medem a experiência e não apenas a estrutura.

**PCG orientada pela experiência.** Yannakakis e Togelius (2011) propõem gerar conteúdo em função de um modelo da
experiência do jogador. O ajuste dinâmico de dificuldade (*dynamic difficulty adjustment*, DDA) é um caso simples desta
ideia: o desafio é ajustado ao desempenho do jogador para o manter num estado de *flow*, entre o tédio e a ansiedade
(Csikszentmihalyi, 1990; Hunicke, 2005).

## 2.2 Geração de labirintos

Um labirinto numa grelha corresponde a um grafo no qual as células são vértices e as passagens são arestas. Um
labirinto **perfeito** — sem ciclos e com um único caminho entre quaisquer duas células — é uma **árvore de
cobertura** desse grafo, razão pela qual a maioria dos algoritmos de geração de labirintos são algoritmos de geração
de árvores de cobertura aleatórias (Buck, 2015). Entre os mais conhecidos encontram-se o *Recursive Backtracker*, uma
pesquisa em profundidade aleatória; as versões aleatórias dos algoritmos de árvore de cobertura mínima de Prim (1957)
e de Kruskal (1956); a *Recursive Division*, que, em vez de escavar passagens, parte de uma sala vazia e acrescenta
paredes; e os algoritmos de Aldous-Broder e de Wilson, que geram árvores de cobertura uniformes, isto é, nas quais
todos os labirintos possíveis são igualmente prováveis (Wilson, 1996).

Cada algoritmo tem um **viés** característico, visível no comprimento dos corredores, na quantidade de becos sem saída
e na forma do caminho de solução. Buck (2011, 2015) descreve e visualiza estas diferenças, e o tutorial da Catlike
Coding (s.d.) mostra como construir e percorrer um labirinto em Unity. Labirintos com ciclos obtêm-se removendo becos
sem saída após a geração, uma operação designada por *braiding*.

## 2.3 Algoritmos de pesquisa

Encontrar o caminho num labirinto é um problema de pesquisa em grafos (Russell & Norvig, 2020). A **pesquisa em
largura** (BFS) é completa e ótima quando os custos são uniformes; a **pesquisa em profundidade** (DFS) consome, em
muitos casos, menos memória, mas não garante o caminho mais curto quando existem ciclos; o algoritmo de
**Dijkstra** (1959) generaliza a BFS para custos não uniformes; e o **A\*** (Hart et al., 1968) usa uma heurística para orientar a
pesquisa e mantém-se ótimo se a heurística for admissível. Numa grelha, a distância de Manhattan é a heurística
habitual, mas ignora as paredes, pelo que a sua utilidade depende da estrutura do labirinto.

## 2.4 Mecânicas de jogo e agentes

**Portas e chaves.** Os puzzles de portas e chaves são uma forma clássica de estruturar a exploração em jogos de
aventura. Dormans (2010) e Dormans e Bakkes (2011) geram estas estruturas com gramáticas, separando a missão (a
sequência de objetivos) do espaço onde esta decorre. Neste trabalho adota-se uma abordagem mais simples: as portas e
as chaves são colocadas sobre um labirinto já gerado, com garantia de solubilidade por construção.

**Personagens não jogáveis.** O comportamento de personagens não jogáveis (NPC) é frequentemente modelado com
**máquinas de estados finitas** (FSM), que são simples, previsíveis e fáceis de depurar, combinadas com algoritmos de
pesquisa de caminhos, como o A\*, para a navegação (Millington & Funge, 2009).

## 2.5 Algoritmos genéticos

Os algoritmos genéticos (Goldberg, 1989) mantêm uma população de soluções candidatas, codificadas como genomas, e
fazem-na evoluir por seleção, recombinação (*crossover*) e mutação, guiados por uma função de *fitness*. Em PCG, a
escolha da representação é crítica: uma representação direta pode originar muitos indivíduos inválidos, que exigem
reparação ou penalização, enquanto uma representação indireta pode garantir a validade por construção, à custa de
restringir o espaço de procura (Togelius et al., 2011). O Capítulo 4 ilustra as duas faces desta escolha.

# 3. Desenho do sistema

## 3.1 Arquitetura

O sistema está organizado em camadas (@tbl:camadas). A lógica de geração, resolução, medição e modelação da
dificuldade é escrita em C# puro, sem dependência de `MonoBehaviour`; apenas as camadas de apresentação usam a API do
Unity.

| Camada | Módulos (`Assets/Scripts/`) | Responsabilidade |
|---|---|---|
| Representação | `Core/` | `MazeGrid`, interfaces `IMazeGenerator` e `IMazeSolver`, *Union-Find*, *heap* binário |
| Lógica | `Generation/`, `Solving/`, `Metrics/`, `Difficulty/`, `Puzzles/`, `Npcs/`, `Playtesting/` | geradores, algoritmos de resolução, métricas, níveis de dificuldade, portas e chaves, guardas, sessões de teste |
| Avaliação | `Experiments/`, `Editor/` | bateria de experiências com exportação para CSV; janela do Editor |
| Apresentação | `Visualization/`, `Gameplay/`, `UI/` | desenho do labirinto, do jogador e dos guardas; painel da aplicação |

Table: Camadas da arquitetura do sistema e respetivos módulos. {#tbl:camadas}

Esta separação traz três vantagens. Em primeiro lugar, facilita os **testes**: a lógica é executada nos testes
EditMode (NUnit) sem necessidade de cena nem de modo *Play*. O projeto inclui 74 testes que verificam, entre outros
aspetos, que os labirintos são perfeitos e solúveis, que os algoritmos de resolução são ótimos, que os puzzles têm
solução e que a ordem das sessões de teste é contrabalançada. Em segundo lugar, melhora o **desempenho**: a geração e
as experiências são executadas numa *thread* separada (`Task.Run`) sem bloquear a interface, o que só é possível
porque não manipulam objetos do Unity. Em terceiro lugar, permite a **reutilização**: o mesmo código serve o jogo, a
janela de experiências e os testes — por exemplo, a máquina de estados dos guardas é usada tanto pelo jogo como pela
simulação das experiências. O código está ainda dividido em três *assembly definitions* (`MazePCG`, `MazePCG.Editor` e
`MazePCG.Tests`), o que isola a compilação e impede que o código de jogo dependa do Editor.

## 3.2 Representação do labirinto

O labirinto é representado por uma grelha de W×H células, na qual cada célula guarda as suas quatro paredes numa
máscara de 4 bits (N = 1, E = 2, S = 4, O = 8). As células são indexadas por `y·W + x`. A operação de abrir uma
passagem (`Carve`) atualiza a parede em ambas as células, o que mantém a representação consistente, e as paredes do
contorno nunca são removidas.

Esta representação é equivalente a um grafo cujos vértices são as células e cujas arestas são as passagens abertas.
Existem (W−1)·H + W·(H−1) paredes internas, isto é, arestas possíveis. Um **labirinto perfeito** é uma **árvore de
cobertura** desta grelha, com exatamente W·H − 1 passagens. Esta equivalência sustenta grande parte do projeto: os
geradores construtivos são algoritmos clássicos de árvores de cobertura, o genoma do algoritmo genético atribui um
peso a cada aresta e as métricas estruturais são propriedades de grafos (graus, distâncias e número ciclomático).

Foi considerada, como alternativa, uma grelha de *tiles* na qual as paredes ocupam células inteiras, como no tutorial
da Catlike Coding (s.d.). Esta alternativa foi rejeitada por duplicar a resolução da grelha e tornar menos direta a
ligação aos algoritmos de grafos. A representação escolhida ocupa 1 byte por célula. Os algoritmos de resolução e as
métricas usam o método `OpenNeighbourIndex`, que devolve o índice do vizinho acessível sem criar objetos, para que o
tempo medido reflita o algoritmo e não o *garbage collector*. A entrada e a saída fazem parte do labirinto (`Start` e
`Exit`) e são escolhidas na fase de pós-processamento (Secção 4.7).

## 3.3 Determinismo e reprodutibilidade

As experiências exigem 30 sementes por configuração e resultados reprodutíveis. Para esse efeito, toda a
aleatoriedade usa `System.Random(seed)`, com uma instância por geração, e não `UnityEngine.Random`, que tem estado
global e só pode ser usado na *thread* principal. Os passos posteriores à geração (*braiding*, entrada e saída, portas
e guardas) usam sementes derivadas da original — por exemplo, `seed·31 + 17` —, de modo a não dependerem da ordem das
chamadas. Por fim, o *heap* binário desempata por uma segunda chave e, em último caso, pela ordem de inserção, para que
o Dijkstra e o A\* expandam sempre os mesmos nós. Em consequência, a mesma semente produz sempre o mesmo labirinto, as
mesmas métricas e a mesma resolução. A Secção 7.1 confirma esta propriedade: duas execuções completas das experiências,
dentro e fora do Unity, produziram métricas idênticas, variando apenas os tempos de execução.

## 3.4 Visualização e interface

O chão do labirinto é um único *quad* com uma textura de W×H píxeis (um píxel por célula, com filtragem *point*), pelo
que colorir as células exploradas, o caminho ou o rasto do jogador consiste apenas em escrever píxeis, sem criar
milhares de objetos. As paredes são cubos combinados numa única *mesh* (`CombineMeshes`, com índices de 32 bits), o que
resulta numa única *draw call* mesmo num labirinto de 60×60. A câmara é ortográfica, com vista de cima, e é ajustada
para que o labirinto caiba ao lado do painel. O jogador é representado por uma esfera, as chaves por losangos em
rotação, as portas por blocos com a cor da respetiva chave e os guardas por cápsulas cuja cor indica o estado
(patrulha, perseguição, busca ou regresso).

A aplicação (`MazeApp`) é criada automaticamente ao abrir a cena (`RuntimeInitializeOnLoadMethod`), pelo que a cena não
requer configuração. A interface usa IMGUI: é escrita apenas em código, não depende de *assets* e é suficiente para um
painel de ferramentas. Inclui secções para a geração (com os parâmetros de cada algoritmo e os níveis de dificuldade),
as métricas (incluindo a curva de convergência do algoritmo genético), a resolução (com animação dos algoritmos e
comparação lado a lado), o jogo (incluindo a dificuldade adaptativa), os testes com jogadores e as experiências. As
experiências podem também ser executadas numa janela do Editor (**Tools ▸ Maze PCG ▸ Experiências**), com barra de
progresso e cancelamento; o `ExperimentRunner` é implementado como um iterador que devolve o progresso, o que lhe
permite servir as duas interfaces. Os resultados são exportados para CSV e analisados em Python
(`Experiments/analyze.py`).

## 3.5 Correspondência com os requisitos

A @tbl:requisitos indica onde cada requisito do enunciado está implementado e em que secção do relatório é descrito.

| Requisito | Implementação | Secção |
|---|---|---|
| R01 Geração construtiva e baseada em pesquisa | `Generation/Constructive`, `Generation/SearchBased` | 4 |
| R02 Várias dimensões | qualquer W×H entre 4 e 60; experiências em 10, 20 e 30 | 4, 7 |
| R03 Caminho garantido | árvores de cobertura; descodificação do AG | 4 |
| R04 BFS e A\* | `Solving/Solvers.cs` (e ainda DFS e Dijkstra) | 5 |
| R05 Métricas | `Metrics/MazeMetrics.cs` | 6.1 |
| R06 Experiências | `Experiments/ExperimentRunner.cs` | 7 |
| R07 Função de *fitness* | `Generation/SearchBased/MazeFitness.cs` | 6.3 |
| R08 Interface | `UI/`, `Visualization/` | 3.4 |
| R09 Portas e chaves | `Puzzles/LockAndKey.cs` | 4.8, 5.6 |
| R10 NPC | `Npcs/Guards.cs` | 4.8, 5.7 |
| R11 Dificuldade adaptativa | `Difficulty/Difficulty.cs` | 6.5 |
| R12 Testes com jogadores | `Playtesting/`, `UI/MazeApp.Playtest.cs` | 8 |

Table: Correspondência entre os requisitos do enunciado, a implementação e as secções do relatório. {#tbl:requisitos}

# 4. Algoritmos de geração de labirintos

Seguindo a taxonomia de Yannakakis e Togelius (2018, Cap. 4), foram implementadas duas famílias de geradores: os
**construtivos**, que geram o labirinto numa única passagem sem avaliar o resultado, e os **baseados em pesquisa**, nos
quais um algoritmo de otimização percorre o espaço de labirintos guiado por uma função de avaliação (Togelius et al.,
2011). Todos os geradores implementam a mesma interface, `Generate(width, height, seed)`. A @fig:exemplos mostra um
labirinto de cada gerador, com a mesma semente e a mesma dimensão.

![Exemplos de labirintos 20×20 gerados com a semente 1000, com entrada (verde) e saída (vermelho) em cantos opostos; a linha laranja é o caminho de solução.](figuras/exemplos_labirintos.png){#fig:exemplos width=88%}

## 4.1 *Recursive Backtracker* (DFS aleatória)

O algoritmo parte de uma célula aleatória e avança para um vizinho ainda não visitado, escolhido ao acaso, abrindo a
parede entre ambos. Quando a célula atual não tem vizinhos por visitar, recua (*backtrack*) até uma célula que os
tenha, e termina quando todas as células foram visitadas. A implementação é iterativa, com uma pilha explícita, para
não esgotar a pilha de chamadas em labirintos grandes; a complexidade é O(n) em tempo e em memória, sendo n o número de
células.

Como avança sempre o mais longe possível antes de recuar, o algoritmo cria **corredores longos e sinuosos com poucas
bifurcações**. Em 30×30 apresenta apenas 10 % de becos sem saída, um fator de ramificação de 1,11 e a solução mais
tortuosa entre os construtivos (4,1); os becos existentes são, contudo, os mais profundos (2,5 células em média).

## 4.2 Prim aleatório

Foi usada a versão simplificada baseada em «células de fronteira»: uma célula aleatória é incluída no labirinto e os
seus vizinhos passam a constituir a fronteira; em cada passo, uma célula da fronteira escolhida ao acaso é ligada a um
vizinho que já pertence ao labirinto, e os vizinhos dessa célula são acrescentados à fronteira. Ao contrário do
algoritmo original (Prim, 1957), não existem pesos: a escolha uniforme na fronteira desempenha o mesmo papel. A remoção
de um elemento da fronteira troca-o com o último, com custo O(1), e o algoritmo é O(n).

O labirinto cresce a partir de um centro, com **muitas ramificações e becos curtos** (35 % de becos em 30×30). O
caminho entre cantos opostos é quase retilíneo (tortuosidade de 1,15), pelo que o desafio reside nas muitas escolhas
locais e não no comprimento do percurso.

## 4.3 Kruskal aleatório

O algoritmo baralha todas as paredes internas e percorre-as por essa ordem, removendo cada parede que ligue duas
regiões ainda separadas. A estrutura *Union-Find*, com compressão de caminho e união por *rank*, responde à pergunta
«estas duas células já estão ligadas?» em tempo quase constante, pelo que a complexidade é O(E·α(n)), acrescida do
custo de baralhar as E arestas.

A textura resultante é semelhante à do Prim, mas mais homogénea, porque o labirinto cresce em muitos pontos em
simultâneo: 30 % de becos e tortuosidade de 1,6 em 30×30. O Kruskal é também a base do descodificador do algoritmo
genético (Secção 4.5).

## 4.4 *Recursive Division*

Trata-se de um algoritmo de «adição de paredes»: parte de uma sala sem paredes internas, divide-a com uma parede reta
que tem uma única abertura e repete o processo em cada metade, até as regiões terem largura ou altura unitária. A
orientação de cada parede corta a dimensão maior da região (ao acaso, se esta for quadrada), para evitar regiões muito
alongadas. Como cada parede tem exatamente uma abertura, o resultado continua a ser uma árvore de cobertura. A
implementação usa uma pilha explícita.

O algoritmo produz **paredes longas e retas** e uma estrutura hierárquica em «caixas», com estrangulamentos (as
aberturas) pelos quais o caminho tem obrigatoriamente de passar. É o gerador mais rápido (0,07 ms em 30×30), porque o
seu trabalho é proporcional ao número de paredes colocadas.

## 4.5 Algoritmo genético

**Representação.** A decisão de desenho mais importante foi a escolha da representação. Uma representação **direta**,
com um bit por parede, produz facilmente labirintos desconexos ou sem solução e obrigaria a reparar ou a penalizar esses
indivíduos. Optou-se, por isso, por uma representação **indireta**, na qual o genoma é um vetor de pesos reais em
[0, 1], um por parede interna (180, 760 e 1 740 genes em 10×10, 20×20 e 30×30, respetivamente).

A descodificação aplica o algoritmo de Kruskal **pela ordem dos pesos**, construindo a árvore de cobertura mínima, e
abre ainda as paredes que ficaram fechadas mas têm peso inferior a um limiar (0,03), o que permite criar ciclos. Esta
representação tem três propriedades relevantes. Primeiro, **todos os genomas são válidos**: qualquer vetor de pesos
origina um labirinto conexo, pelo que o requisito R03 é garantido pela própria representação, sem reparação nem
penalizações. Segundo, **a população inicial é constituída por labirintos de Kruskal aleatório**: pesos uniformes
equivalem a uma ordem aleatória das paredes, pelo que a pesquisa parte exatamente do gerador da Secção 4.3, o que
explica que o algoritmo genético herde a textura do Kruskal (Secção 7.3). Terceiro, **os operadores preservam o
significado**: alterar um peso modifica a posição dessa parede na ordenação e apenas afeta a escolha dentro dos ciclos
que ela fecha, o que constitui uma alteração local.

**Operadores e parâmetros.** A @tbl:ga resume os operadores genéticos e os parâmetros usados, bem como a justificação
de cada escolha.

| Componente | Escolha | Justificação |
|---|---|---|
| População e gerações | 40 indivíduos, até 80 gerações | até 3 200 avaliações, cerca de 1,3 s em 30×30 |
| Seleção | torneio de tamanho 3 | pressão seletiva moderada e independente da escala da *fitness* |
| Recombinação | 2 pontos, taxa de 0,9 | as paredes estão ordenadas linha a linha, pelo que um segmento contíguo do genoma corresponde a uma faixa de linhas vizinhas, o que preserva blocos espaciais |
| Mutação | gaussiana, probabilidade 0,02 por gene, σ = 0,25, limitada a [0, 1] | altera em média 2 % dos pesos, isto é, produz alterações pequenas e locais |
| Elitismo | 2 indivíduos | a melhor *fitness* nunca piora |
| Paragem | 80 gerações ou 30 gerações sem melhoria | evita gastar avaliações quando a pesquisa estagnou |

Table: Operadores e parâmetros do algoritmo genético. {#tbl:ga}

Cada avaliação descodifica o genoma (ordenação em O(E log E)), calcula as métricas (O(n), Secção 6.1) e aplica a função
de *fitness* (Secção 6.3). O gerador regista a melhor *fitness* e a *fitness* média de cada geração, que a interface
apresenta como curva de convergência.

## 4.6 Comparação e justificação das escolhas

A @tbl:geradores compara os cinco geradores quanto à família, à complexidade e à textura dos labirintos produzidos.

| Gerador | Família | Complexidade | Textura | Becos (30×30) | Tortuosidade (30×30) |
|---|---|---|---|---|---|
| *Recursive Backtracker* | construtivo, escavação | O(n) | corredores longos, poucas ramificações | 10 % | 4,1 |
| Prim aleatório | construtivo, escavação | O(n) | radial, muitos becos curtos | 35 % | 1,15 |
| Kruskal aleatório | construtivo, escavação | O(E·α(n)) | homogénea, muitos becos curtos | 30 % | 1,6 |
| *Recursive Division* | construtivo, adição de paredes | O(n) | paredes retas, «caixas» | 27 % | 2,05 |
| AG (3 funções de *fitness*) | baseado em pesquisa | 3 200 × O(E log E) | depende da *fitness* | 26–30 % | 4,5–5,2 |

Table: Comparação dos geradores implementados. {#tbl:geradores}

Os geradores construtivos foram escolhidos para cobrir os dois extremos referidos no enunciado — corredores longos
(*Recursive Backtracker*) e ramificação frequente (Prim) —, a que se juntaram o Kruskal, que serve de base ao algoritmo
genético, e uma família diferente, de adição de paredes em vez de escavação (*Recursive Division*). Nenhum destes
algoritmos gera árvores de cobertura uniformes, o que exigiria os algoritmos de Aldous-Broder ou de Wilson (Buck,
2015). Cada um tem um viés próprio, e é precisamente essa diferença que a análise de expressividade da Secção 7.3 põe em
evidência.

O algoritmo genético oferece **controlo**: produz labirintos que nenhum construtivo alcança, com soluções longas e
muitos becos em simultâneo. O preço é um aumento de cerca de quatro ordens de grandeza no tempo de geração e uma menor
variedade dentro de cada objetivo.

## 4.7 Pós-processamento

O *braiding* remove uma fração dos becos sem saída abrindo uma parede adicional em cada um, de preferência em direção
a outro beco, o que elimina ambos. Esta operação cria ciclos e, portanto, caminhos alternativos, e constitui o
principal parâmetro para facilitar um labirinto. A entrada e a saída podem ser colocadas segundo três estratégias:
em cantos opostos; com a saída na célula mais distante da entrada (calculada por uma BFS); ou nos extremos do diâmetro
do labirinto, calculado por duas BFS, o que é exato em árvores e uma aproximação na presença de ciclos.

## 4.8 Conteúdo adicional: portas e chaves (R09) e guardas (R10)

**Portas e chaves.** O gerador de puzzles (`LockKeyGenerator`) garante que o puzzle tem solução **por construção**. O
procedimento é o seguinte:

1. calcular o caminho mais curto entre a entrada e a saída;
2. selecionar como candidatas a porta as passagens do caminho que são **pontes**, isto é, cuja remoção torna a saída
   inalcançável. Cada candidata é testada com uma BFS, em O(L·n), o que é mais simples do que o algoritmo de pontes de
   Tarjan (1974) e suficiente para as dimensões usadas. Num labirinto perfeito todas as passagens são pontes; com
   *braiding*, só as pontes garantem que a porta não pode ser contornada;
3. distribuir as k portas ao longo do caminho, com alguma aleatoriedade;
4. colocar a chave i na zona alcançável a partir da entrada com a porta i e as seguintes fechadas, de preferência na
   parte nova dessa zona (posterior à porta i−1), de modo a criar uma sequência. Com a estratégia `MaxDetour`, a chave é
   colocada entre os 15 % de células mais afastadas do caminho.

Por indução, a chave i é sempre alcançável quando as portas 0, …, i−1 já estão abertas, pelo que o puzzle tem
necessariamente solução. O agente da Secção 5.6 confirma esta propriedade em todos os 630 puzzles das experiências.

**Colocação dos guardas.** As rotas dos guardas começam longe da entrada e umas das outras, por amostragem do ponto
mais distante. A distância mínima à entrada é max(4, d<sub>max</sub>/4), em que d<sub>max</sub> é a maior distância a
partir da entrada; a âncora de cada rota é escolhida ao acaso entre os 30 % de candidatos mais afastados da entrada e
dos guardas já colocados; e a rota de patrulha é um caminho de até 8 células a partir da âncora que não atravessa
portas fechadas.

# 5. Algoritmos de resolução de labirintos

## 5.1 Formulação

A resolução de um labirinto é formulada como um problema de pesquisa em grafos (Russell & Norvig, 2020), no qual o
estado é a célula atual, as ações são os movimentos para uma célula vizinha através de uma passagem aberta, o custo é
unitário por passo e o objetivo é a saída. Os quatro algoritmos de resolução partilham uma classe base que mede o tempo
de execução (`Stopwatch`), reconstrói o caminho e regista as métricas pedidas no enunciado, definidas na @tbl:metricas-solver.
A ordem de expansão dos nós é guardada para a animação na interface, mas é desativada nas experiências para não afetar
o tempo medido.

| Métrica | Definição |
|---|---|
| Nós explorados | nós retirados da fronteira e expandidos |
| Nós gerados | nós inseridos na fronteira |
| Iterações | iterações do ciclo principal, incluindo entradas obsoletas retiradas do *heap* |
| Fronteira máxima | tamanho máximo da fila ou da pilha, como aproximação do consumo de memória |
| Comprimento do caminho | número de células do caminho encontrado |

Table: Métricas registadas pelos algoritmos de resolução. {#tbl:metricas-solver}

## 5.2 Pesquisa em largura (BFS)

A BFS explora o labirinto por camadas de distância, usando uma fila FIFO. Cada célula é marcada como visitada no momento
em que entra na fila, pelo que entra uma única vez. O algoritmo é **completo e ótimo** com custos uniformes e executa em
O(V + E), que numa grelha corresponde a O(n).

## 5.3 Pesquisa em profundidade (DFS)

A DFS segue um corredor até ao fim antes de recuar, usando uma pilha. **Não é ótima** na presença de ciclos. Foi incluída
como termo de comparação, por ser equivalente a um jogador que explora sem saber onde se encontra a saída. Em labirintos
perfeitos encontra o único caminho existente, frequentemente explorando menos nós do que a BFS (Secção 7.4).

## 5.4 Dijkstra

O algoritmo de Dijkstra (1959) expande os nós por ordem crescente do custo acumulado g(n), usando um *heap* binário. A
implementação usa remoção preguiçosa (*lazy deletion*): em vez de atualizar a prioridade de um nó, volta a inseri-lo e
ignora a entrada antiga quando esta sai do *heap*. O custo de cada passo é dado por um método virtual (`StepCost`),
preparado para terrenos com custos diferentes. Com custos uniformes, o Dijkstra expande os mesmos nós que a BFS e paga
apenas o custo O(log n) das operações do *heap*, pelo que a comparação entre ambos ilustra o custo da fila de
prioridade.

## 5.5 A\*

O A\* expande os nós por ordem de f(n) = g(n) + h(n) (Hart et al., 1968), sendo h a distância de Manhattan à saída.
Numa grelha 4-conexa com custo unitário, esta heurística é **admissível e consistente**, pelo que o caminho encontrado é
ótimo e cada nó é fechado uma única vez. Os empates são resolvidos primeiro pelo menor valor de h, o que favorece os nós
mais próximos da saída, e depois pela ordem de inserção. A implementação suporta ainda um peso na heurística
(*Weighted A\**), que torna a pesquisa mais rápida mas não ótima; esta variante não foi usada nas experiências.

A distância de Manhattan ignora as paredes. Num labirinto, a saída «parece próxima» com frequência enquanto o corredor
se afasta dela, pelo que a qualidade da heurística depende da estrutura do labirinto. A Secção 7.4 mostra que o A\*
explora 29 % dos nós explorados pela BFS nos labirintos do Prim, mas 98 % nos do algoritmo genético.

## 5.6 Agente para portas e chaves

Na presença de portas, a célula deixa de ser um estado suficiente, porque possuir ou não uma chave altera as ações
possíveis. O `KeyDoorSolver` executa, por isso, uma BFS no espaço de estados (célula, chaves recolhidas). As chaves são
codificadas como uma máscara de k bits e o estado como `máscara·n + célula`, pelo que o espaço tem n·2<sup>k</sup>
estados. Ao entrar numa célula com uma chave, o bit correspondente é ativado, e uma porta só pode ser atravessada se o
bit da respetiva chave estiver ativo.

O resultado é o percurso mais curto que recolhe as chaves necessárias, podendo repetir células (por exemplo, entrar num
beco para recolher uma chave e regressar). O agente serve para validar os puzzles e para medir o **desvio** que as
chaves impõem ao percurso (Secção 7.5). Na prática, explora cerca de 44 % do espaço de estados.

## 5.7 Agentes NPC: guardas (R10)

Cada guarda é controlado por uma máquina de estados finita com quatro estados (@fig:fsm). A perceção é feita por linha
de visão ao longo de corredores retos, com um alcance de 6 células, bloqueada por paredes e portas fechadas; numa vista
de cima, esta é uma aproximação simples de «ver até ao fundo do corredor». O comportamento associado a cada estado é
descrito na @tbl:fsm.

![Máquina de estados finita dos guardas. As transições a vermelho correspondem à deteção do jogador a partir dos estados de busca e de regresso.](figuras/fsm_guardas.png){#fig:fsm width=72%}

| Estado | Comportamento |
|---|---|
| Patrulha | percorre a rota em vaivém |
| Perseguição | A\* até à última posição conhecida do jogador, recalculado a cada passo porque o alvo se move |
| Busca | passeio aleatório, sem voltar para trás, durante 8 passos |
| Regresso | A\* até ao ponto da rota onde o guarda se encontrava |

Table: Comportamento dos guardas em cada estado da máquina de estados. {#tbl:fsm}

A navegação recebe um predicado de passagem. Os guardas não possuem chaves: só atravessam portas que o jogador já
abriu e não veem através de portas fechadas. Optou-se por uma FSM porque, com apenas quatro estados, é mais simples e
transparente do que uma *behaviour tree*, e cada transição pode ser testada isoladamente (`NpcTests`). A lógica
(`GuardAgent`) não depende do Unity: no jogo, um componente (`GuardController`) limita-se a desenhar o guarda e a
avançar a lógica a um ritmo configurável (3 células/s por omissão), enquanto nas experiências a mesma lógica é
executada numa simulação com um jogador automático (Secção 7.6).

# 6. Modelação da dificuldade e da função de *fitness*

## 6.1 Métricas estruturais (R05)

Todas as métricas são calculadas em O(n), a partir de uma BFS desde a entrada e de uma passagem pelas células, o que
permite avaliá-las milhares de vezes dentro da função de *fitness*. A @tbl:metricas apresenta a definição de cada
métrica e a sua relação com a dificuldade.

| Métrica | Definição | Relação com a dificuldade |
|---|---|---|
| Comprimento da solução | células do caminho mais curto; o rácio divide pelo número de células | mais caminho implica mais tempo e mais oportunidades de erro |
| Tortuosidade | passos da solução / distância de Manhattan entre entrada e saída | quanto o caminho se afasta da direção «óbvia» |
| Becos sem saída | células com uma só abertura, excluindo a entrada e a saída | armadilhas que obrigam a retroceder |
| Profundidade dos becos | comprimento do corredor desde o beco até à primeira interseção | um beco profundo é mais custoso de descobrir |
| Interseções e fator de ramificação | células com 3 ou mais aberturas; média de (aberturas − 1) nas células que não são becos | número de escolhas por célula |
| Ciclos | número ciclomático: arestas − células + componentes | caminhos alternativos tornam o labirinto mais permissivo |
| Decisões no caminho | células da solução com 2 ou mais opções de avanço, sem contar o retrocesso | pontos onde o jogador se pode enganar |
| Viragens | mudanças de direção ao longo da solução | relacionadas com a carga de orientação |
| Diversidade | distância de Hamming entre paredes, normalizada e média sobre pares | variedade do gerador (Secção 7.3) |

Table: Métricas estruturais dos labirintos. {#tbl:metricas}

Estas métricas cobrem os fatores que o enunciado indica para a dificuldade: a dimensão (largura e altura), o
comprimento do caminho (comprimento da solução), os becos sem saída (número e profundidade), as interseções e
ramificações (fator de ramificação), os caminhos alternativos (ciclos), a complexidade espacial (tortuosidade e
viragens) e as decisões (decisões no caminho).

## 6.2 Pontuação de dificuldade

As métricas são agregadas numa pontuação de dificuldade *D* ∈ [0, 1], definida pela @eq:dificuldade, na qual *N* é o
número de células, *r*<sub>s</sub> o rácio da solução, *d* a densidade de decisões, *r*<sub>b</sub> o rácio de becos e
*r*<sub>c</sub> o rácio de ciclos. Cada termo é normalizado e limitado a [0, 1].

$$
\begin{aligned}
D ={} & \text{0,30}\,\min\!\left(1, \dfrac{N}{1600}\right) + \text{0,25}\,\min\!\left(1, \dfrac{r_s}{\text{0,5}}\right) + \text{0,20}\,\min\!\left(1, \dfrac{d}{\text{0,4}}\right) \\
& + \text{0,15}\,\min\!\left(1, \dfrac{r_b}{\text{0,3}}\right) + \text{0,10}\left(1 - \min\!\left(1, \dfrac{r_c}{\text{0,1}}\right)\right)
\end{aligned}
$$ {#eq:dificuldade}

A dimensão tem o maior peso por ser o fator com efeito mais direto no tempo de jogo (o termo atinge 1 em 40×40). O
comprimento da solução e as decisões surgem a seguir, por serem os pontos onde o jogador gasta tempo e comete erros. Os
becos sem saída funcionam como armadilhas, mas um beco curto tem pouco custo; os ciclos facilitam a navegação, porque
oferecem caminhos alternativos, e por isso entram com sinal negativo. As constantes de normalização correspondem,
aproximadamente, aos valores máximos observados nas experiências; por exemplo, o rácio da solução raramente excede 0,5.

Esta pontuação tem limitações. Os pesos foram definidos manualmente e a pontuação ignora as portas e os guardas. Além
disso, na Secção 7.3 a pontuação classifica o *Recursive Backtracker* como o gerador mais fácil, contra a intuição de
que os seus corredores longos e becos profundos são difíceis para um jogador humano. O estudo piloto do Capítulo 8
fornece uma primeira indicação a este respeito: a dificuldade percebida acompanhou os níveis, mas, entre geradores,
seguiu o comprimento da solução e não a pontuação, e os becos quase não tiveram influência. A calibração dos pesos
exige um número maior de participantes.

## 6.3 Funções de *fitness* (R07)

Foram desenhadas quatro funções de *fitness* (@tbl:fitness), todas com valores em [0, 1] e com valor 0 para um labirinto
sem solução. Esta situação não chega a ocorrer, devido à representação usada, mas a verificação mantém-se por
segurança. Cada termo é limitado a [0, 1] antes da soma ponderada.

| *Fitness* | Definição | Intenção |
|---|---|---|
| F1 *SolutionLength* | rácio da solução | o objetivo mais simples: uma solução longa |
| F2 *Complexity* | 0,4 · solução/0,5 + 0,3 · becos/0,3 + 0,3 · decisões/0,4 | solução longa **e** muitas armadilhas e escolhas |
| F3 *Engagement* | 0,35 · decisões/0,4 + 0,25 · profundidade dos becos/6 + 0,25 · viragens/0,7 + 0,15 · solução/0,4 | navegação «interessante»: escolhas frequentes, becos profundos que obrigam a retroceder, poucas retas longas e comprimento razoável |
| F4 *TargetDifficulty* | 1 − erro ponderado entre as métricas e os alvos de um perfil (pesos 0,35, 0,25, 0,25 e 0,15 para solução, becos, decisões e ciclos) | gerar um nível com as características pedidas (Secção 6.4) |

Table: Funções de *fitness* do algoritmo genético. {#tbl:fitness}

O comportamento observado (Secção 7.3) confirma, em grande medida, o esperado. A F1 produz labirintos em
«serpentina», com soluções muito longas que, em 10×10, percorrem 68 % das células. A F2 satura em 10×10 (*fitness*
≈ 1,0, com paragem antecipada por volta da geração 50): quando todos os termos atingem o limite, a função deixa de
distinguir os indivíduos. A F3 gera os becos mais profundos em 10×10, mas em 30×30 não supera o *Recursive
Backtracker*, porque, partindo de árvores de Kruskal, a pesquisa não chega a estruturas de corredores longos em 80
gerações. Por fim, nenhuma das três primeiras funções recompensa ciclos e o algoritmo genético quase não os cria; o
limiar de ciclos só é útil com a F4, nos perfis Fácil e Médio, que os pedem. Esta comparação mostra que a forma da
função de *fitness* determina o tipo de labirinto: objetivos simples (F1) são fáceis de otimizar mas pouco
interessantes, e objetivos compostos (F2 e F3) exigem normalizações bem escolhidas para não saturarem precocemente.

## 6.4 Níveis de dificuldade

Cada nível de dificuldade é definido por um perfil (`DifficultyProfile`), apresentado na @tbl:niveis.

| Nível | Dimensão | *Braid* | Saída | Portas | Guardas | Alvos (solução / becos / decisões / ciclos) | Pontuação |
|---|---|---|---|---|---|---|---|
| Fácil | 10×10 | 0,6 | cantos opostos | 0 | 0 | 0,20 / 0,05 / 0,15 / 0,08 | 0–0,38 |
| Médio | 20×20 | 0,25 | cantos opostos | 1 | 1 | 0,20 / 0,15 / 0,25 / 0,03 | 0,38–0,55 |
| Difícil | 30×30 | 0 | mais distante | 2 | 2 | 0,30 / 0,25 / 0,35 / 0 | 0,55–0,72 |
| *Expert* | 40×40 | 0 | diâmetro | 3 | 3 | 0,40 / 0,30 / 0,40 / 0 | 0,72–1 |

Table: Perfis dos níveis de dificuldade. {#tbl:niveis}

O processo de geração depende da família do gerador. Nos construtivos é usada uma estratégia de *generate-and-test*: o
sistema gera o labirinto, aplica o *braiding*, coloca a entrada e a saída e calcula a pontuação, repetindo até 10 vezes
(com sementes `s + a·7919`) até a pontuação cair no intervalo do nível; se nenhuma tentativa o conseguir, é mantida a
mais próxima. No algoritmo genético, a *fitness* F4 com os alvos do perfil guia diretamente a pesquisa, com um máximo de
2 tentativas devido ao custo computacional. Em ambos os casos, as portas e os guardas são colocados no final. Os
limites dos intervalos (0,38, 0,55 e 0,72) foram ajustados à distribuição das pontuações observada nas experiências,
para que cada nível seja atingível com os geradores construtivos.

## 6.5 Dificuldade adaptativa (R11)

A dificuldade adaptativa procura manter o desafio próximo da competência do jogador, de acordo com a noção de *flow*
(Csikszentmihalyi, 1990) e com o ajuste dinâmico de dificuldade (Hunicke, 2005). Em vez de alternar entre os quatro
níveis discretos, é usado um nível contínuo t ∈ [0, 1] (0 = Fácil, 1 = *Expert*), que começa em 0,25. O perfil é
interpolado entre os dois níveis vizinhos: a dimensão, o *braid*, os alvos e o intervalo de pontuação são interpolados
linearmente, o número de portas e de guardas é arredondado e a estratégia de colocação da saída muda a meio do
intervalo.

Em cada tentativa são medidas a **eficiência**, definida como a razão entre os passos ótimos e os passos dados (0 se o
jogador não chegar à saída), e o **ritmo**, em segundos por passo ótimo. O nível é atualizado segundo a regra da
@tbl:adaptativa, com um passo de 0,12.

| Resultado da tentativa | Variação do nível |
|---|---|
| Não chegou à saída (desistiu, foi apanhado ou esgotou o tempo) | −0,12 |
| Eficiência < 0,4 ou ritmo ≥ 1,2 s por passo | −0,12 |
| Eficiência ≥ 0,7 e ritmo ≤ 0,45 s por passo | +0,12 |
| Eficiência ≥ 0,7, com ritmo mais lento | +0,06 |
| Restantes casos | 0 |

Table: Regra de atualização da dificuldade adaptativa. {#tbl:adaptativa}

A regra é deliberadamente simples e assimétrica: um insucesso faz descer o nível mais depressa do que um sucesso
mediano o faz subir, para evitar frustração. São necessários nove sucessos claros consecutivos para passar de 0 a 1
(sete a partir do nível inicial). Os limiares (0,4, 0,7, 0,45 s e 1,2 s) foram definidos manualmente; o bloco C dos
testes com jogadores (Capítulo 8) avalia se o ajuste corresponde à perceção dos jogadores.

# 7. Avaliação experimental

## 7.1 Protocolo experimental

A avaliação abrangeu sete variantes de geração: os quatro geradores construtivos (*Recursive Backtracker*, Prim,
Kruskal e *Recursive Division*) e o algoritmo genético com três funções de *fitness* (*SolutionLength*, *Complexity* e
*Engagement*). Cada variante foi executada em três dimensões (10×10, 20×20 e 30×30) com 30 sementes por configuração
(1000 a 1029), num total de 630 labirintos. A entrada e a saída foram colocadas em cantos opostos e não foi aplicado
*braiding*, pelo que todos os labirintos testados são perfeitos (sem ciclos). O algoritmo genético usou os parâmetros
da @tbl:ga. Os quatro algoritmos de resolução (BFS, DFS, Dijkstra e A\* com a distância de Manhattan) foram aplicados a
cada labirinto.

Para avaliar as extensões, foram colocadas em cada labirinto 2 portas com a estratégia `MaxDetour` (chaves afastadas
do caminho), sendo o percurso mais curto que recolhe as chaves calculado pelo `KeyDoorSolver` (R09). Nos mesmos
labirintos, sem portas, foram colocados 2 guardas e simulado um jogador automático que segue o caminho ótimo sem reagir
aos guardas e dá 2 passos por cada passo de um guarda (R10).

As experiências foram executadas no Unity 6.6, precedidas de uma execução de aquecimento (compilação JIT). Os geradores
são determinísticos para cada semente: a mesma bateria executada fora do Unity (.NET 8) produziu exatamente os mesmos
labirintos e as mesmas métricas, variando apenas os tempos de execução. Os resultados são apresentados como média ±
desvio-padrão sobre as 30 sementes; os valores completos encontram-se em `Experiments/results/`.

## 7.2 Tempo de geração e taxa de sucesso

A @tbl:tempos apresenta o tempo de geração de cada variante em 30×30.

| Algoritmo (30×30) | Tempo de geração (ms) |
|---|---|
| *Recursive Division* | 0,07 ± 0,01 |
| Kruskal aleatório | 0,15 ± 0,01 |
| *Recursive Backtracker* | 0,17 ± 0,01 |
| Prim aleatório | 0,30 ± 0,60 |
| AG (*Engagement*) | 1 330 ± 21 |
| AG (*Complexity*) | 1 340 ± 20 |
| AG (*SolutionLength*) | 1 360 ± 38 |

Table: Tempo de geração em labirintos de 30×30 (média ± desvio-padrão, 30 sementes). {#tbl:tempos}

A taxa de sucesso foi de 100 % em todos os algoritmos. Nos construtivos, este resultado decorre de produzirem árvores
de cobertura; no algoritmo genético, decorre da representação, uma vez que a descodificação por Kruskal transforma
qualquer genoma num labirinto conexo, sem reparação nem penalização.

O algoritmo genético é cerca de quatro ordens de grandeza mais lento do que os construtivos: cada labirinto custa até
40 × 80 = 3 200 avaliações, cada uma com uma ordenação de cerca de 1 700 pesos e uma BFS. Ainda assim, cerca de 1,3 s é
um tempo aceitável para gerar níveis fora do jogo, embora não para regenerar o labirinto durante o jogo. O
desvio-padrão elevado do Prim (0,30 ± 0,60 ms) resulta de picos isolados, atribuíveis ao *garbage collector*.

Os tempos absolutos dependem do estado da máquina. Numa execução anterior, com as mesmas sementes, o algoritmo genético
demorou entre 2,2 e 2,8 s e a ordenação dos construtivos foi diferente, enquanto as métricas estruturais e os nós
explorados foram exatamente iguais. Por esse motivo, apenas as comparações relativas de tempo são fiáveis e, para
comparar algoritmos, o número de nós explorados é uma medida mais adequada do que o tempo.

## 7.3 Estrutura dos labirintos

A @tbl:estrutura resume as métricas estruturais em 30×30 e a @fig:er apresenta a análise de expressividade, na qual
cada ponto corresponde a um labirinto, posicionado segundo o rácio de becos sem saída e o comprimento relativo da
solução.

| 30×30 | Solução / células | Rácio de becos | Fator de ramificação | Decisões no caminho | Prof. média dos becos | Tortuosidade | Dificuldade |
|---|---|---|---|---|---|---|---|
| *Rec. Backtracker* | 0,27 ± 0,085 | 0,10 | 1,11 | 22 ± 9 | 2,48 | 4,1 | 0,50 |
| Prim aleatório | 0,075 ± 0,008 | 0,35 | 1,53 | 43 ± 5 | 1,59 | 1,15 | 0,66 |
| Kruskal aleatório | 0,105 ± 0,018 | 0,30 | 1,43 | 49 ± 9 | 1,73 | 1,6 | 0,67 |
| *Rec. Division* | 0,13 ± 0,032 | 0,27 | 1,37 | 52 ± 13 | 1,88 | 2,05 | 0,67 |
| AG (*SolutionLength*) | 0,34 ± 0,015 | 0,29 | 1,41 | 133 ± 10 | 1,66 | 5,2 | 0,78 |
| AG (*Complexity*) | 0,33 ± 0,017 | 0,30 | 1,43 | 139 ± 8 | 1,61 | 5,1 | 0,78 |
| AG (*Engagement*) | 0,29 ± 0,030 | 0,26 | 1,35 | 114 ± 13 | 2,05 | 4,5 | 0,75 |

Table: Métricas estruturais dos labirintos de 30×30, por gerador (média ± desvio-padrão quando indicado). {#tbl:estrutura}

![Análise de expressividade: rácio de becos sem saída × comprimento relativo da solução, por dimensão. Cada ponto representa um labirinto (30 por variante e dimensão).](../../Experiments/results/plots/expressive_range.png){#fig:er width=100%}

Cada gerador ocupa uma região própria do espaço, quase sem sobreposição entre famílias. O *Recursive Backtracker*
forma uma faixa vertical estreita (cerca de 10 % de becos) com grande variação no comprimento da solução: gera
corredores longos e sinuosos, com poucas bifurcações, mas com os becos mais profundos. O Prim situa-se no extremo
oposto, com muitos becos curtos (35 %) e uma solução quase retilínea (tortuosidade de 1,15): é um labirinto
«arbustivo», com muitas escolhas locais mas um caminho principal direto. O Kruskal e a *Recursive Division* situam-se
entre os dois, tendo a *Recursive Division* soluções mais tortuosas, devido às paredes longas com uma única abertura.
O algoritmo genético ocupa uma região que nenhum construtivo alcança — soluções longas e muitos becos em simultâneo —,
com variância baixa: o desvio-padrão do comprimento relativo da solução é de cerca de 0,015, contra 0,085 no *Recursive
Backtracker*. A pesquisa oferece, portanto, **controlo**, mas reduz a **variedade** dentro de cada objetivo.

**Comparação das funções de *fitness*.** A função *SolutionLength* tem o maior efeito em 10×10 (0,68 das células no
caminho, contra 0,36 no *Recursive Backtracker*), vantagem que em 30×30 desce para 0,34 contra 0,27. A função
*Complexity* atinge uma *fitness* próxima de 1,0 em 10×10, com paragem antecipada por volta da geração 50. Em 20×20 e
30×30, nenhuma variante convergiu dentro das 80 gerações: o melhor indivíduo continuava a melhorar (@fig:conv). Com mais
genes (1 740 em 30×30), seriam necessárias mais gerações ou uma população maior, o que constitui um compromisso direto
entre qualidade e tempo de geração. A função *Engagement* produz os becos mais profundos em 10×10 (3,6 células), mas em
30×30 fica abaixo do *Recursive Backtracker* (2,05 contra 2,48), o que indica que o algoritmo genético não consegue
alcançar uma estrutura de corredores longos partindo de árvores aleatórias, porque a representação por pesos favorece
texturas do tipo Kruskal. Por fim, nenhuma função premeia ciclos e o algoritmo genético quase nunca os criou (0,03
ciclos em média, num único caso).

![Convergência do algoritmo genético: melhor *fitness* por geração (média ± desvio-padrão sobre 30 sementes), por dimensão e função de *fitness*.](../../Experiments/results/plots/ga_convergence.png){#fig:conv width=100%}

**Pontuação de dificuldade.** O algoritmo genético obtém as pontuações mais elevadas (0,75–0,78) e o *Recursive
Backtracker* as mais baixas (0,50 em 30×30), porque a pontuação valoriza decisões e becos. No entanto, é plausível que
o *Recursive Backtracker*, com corredores longos e becos profundos, seja *mais* difícil para um jogador humano. O estudo
piloto (Secção 8.4) aponta nesse sentido, uma vez que os dois participantes consideraram o *Recursive Backtracker* mais
difícil do que o Prim e a *Recursive Division*. Esta questão é discutida na Secção 9.5.

**Diversidade.** A distância de Hamming média entre pares de labirintos é de aproximadamente 0,47–0,50 para todos os
algoritmos. Como duas árvores de cobertura aleatórias da mesma grelha diferem sempre em cerca de metade das paredes,
esta métrica não distingue os geradores. A diversidade estrutural observa-se melhor no espaço das métricas — na
dispersão da análise de expressividade e no desvio-padrão das métricas —, onde o algoritmo genético é claramente o
gerador menos diverso.

## 7.4 Resolução

A @tbl:solvers compara os quatro algoritmos de resolução em 30×30, agregando todos os geradores.

| 30×30 (todos os geradores) | Nós explorados | Fração explorada | Fronteira máx. | Tempo (ms) | Ótimo |
|---|---|---|---|---|---|
| BFS | 798 ± 140 | 0,89 | 17 ± 9 | 0,04 | 100 % |
| DFS | 434 ± 160 | 0,48 | 56 ± 27 | 0,02 | 100 %\* |
| Dijkstra | 798 ± 140 | 0,89 | 17 ± 9 | 0,08 | 100 % |
| A\* | 645 ± 260 | 0,72 | 22 ± 13 | 0,085 | 100 % |

Table: Desempenho dos algoritmos de resolução em labirintos de 30×30 (todos os geradores). {#tbl:solvers}

::: {.nota-tabela}
\* Em labirintos perfeitos existe um único caminho, pelo que qualquer pesquisa completa o encontra. A DFS deixa de ser
ótima na presença de ciclos (*braiding*), caso que não foi avaliado.
:::

A BFS e o Dijkstra expandem exatamente os mesmos nós, porque os custos são uniformes; o Dijkstra é cerca de duas vezes
mais lento devido à fila de prioridade (O(log n) por operação, contra O(1) da fila FIFO). O A\* explora, em média, menos
19 % dos nós do que a BFS, mas cada expansão é mais custosa (operações no *heap* e cálculo da heurística), pelo que o
tempo total não melhora nestas dimensões. A eficácia do A\* depende fortemente do gerador (@tbl:astar e @fig:explor).

| Gerador (30×30) | Nós explorados (BFS) | Nós explorados (A\*) | A\* / BFS | Tortuosidade |
|---|---|---|---|---|
| Prim aleatório | 761 | 219 | 29 % | 1,15 |
| Kruskal aleatório | 775 | 501 | 65 % | 1,6 |
| *Recursive Backtracker* | 656 | 612 | 93 % | 4,1 |
| AG (*Complexity*) | 896 | 879 | 98 % | 5,1 |

Table: Nós explorados pela BFS e pelo A\* em função do gerador (30×30, média de 30 labirintos). {#tbl:astar}

![Células exploradas (a azul) pela BFS e pelo A\* em dois labirintos 20×20 (semente 1000): um gerado pelo Prim, de baixa tortuosidade, e outro pelo algoritmo genético (*Complexity*), de alta tortuosidade.](figuras/exploracao_bfs_astar.png){#fig:explor width=100%}

A heurística de Manhattan só é útil quando o caminho real se assemelha à linha reta, isto é, quando a tortuosidade é
baixa. Nos labirintos do algoritmo genético, otimizados para soluções longas e sinuosas, a heurística é
sistematicamente enganadora e o A\* degenera numa BFS mais dispendiosa. Quanto à memória, a DFS explora menos nós, mas
tem a maior fronteira (56, contra 17 da BFS): num labirinto em árvore, a fronteira da BFS mantém-se estreita, porque os
corredores limitam a largura de cada camada, enquanto a DFS acumula na pilha os irmãos de todas as interseções que
atravessa. Todos os tempos ficam abaixo de 1 ms, pelo que, nestas dimensões, a escolha do algoritmo de resolução não
tem impacto no jogo; o número de nós explorados, porém, evidencia bem o comportamento de cada algoritmo.

## 7.5 Portas e chaves (R09)

A @tbl:chaves apresenta o efeito de 2 portas, colocadas com a estratégia `MaxDetour`, no comprimento do percurso.

| 30×30 | Passos sem chaves | Passos com chaves | Desvio (passos) | Com / sem chaves | Estados explorados |
|---|---|---|---|---|---|
| *Rec. Backtracker* | 238 ± 76 | 562 ± 150 | 323 ± 160 | 2,56 ± 1,0 | 1 360 ± 350 |
| Prim aleatório | 67 ± 7 | 156 ± 25 | 89 ± 24 | 2,35 ± 0,39 | 1 570 ± 390 |
| Kruskal aleatório | 93 ± 17 | 207 ± 32 | 114 ± 33 | 2,28 ± 0,49 | 1 580 ± 250 |
| *Rec. Division* | 119 ± 29 | 258 ± 67 | 140 ± 67 | 2,26 ± 0,76 | 1 550 ± 420 |
| AG (*SolutionLength*) | 304 ± 13 | 350 ± 16 | 46 ± 11 | 1,15 ± 0,04 | 1 700 ± 140 |
| AG (*Complexity*) | 297 ± 15 | 340 ± 19 | 43 ± 17 | 1,15 ± 0,06 | 1 740 ± 150 |
| AG (*Engagement*) | 262 ± 27 | 315 ± 20 | 52 ± 18 | 1,21 ± 0,10 | 1 710 ± 130 |

Table: Efeito de 2 portas e chaves (estratégia `MaxDetour`) em labirintos de 30×30. {#tbl:chaves}

Os 630 puzzles são todos solúveis e foram sempre colocadas as 2 portas pedidas, o que confirma a garantia por
construção: as portas ficam em pontes do caminho de solução e cada chave fica na zona alcançável antes da respetiva
porta. **Nos geradores construtivos, as chaves mais do que duplicam o percurso** (2,3 a 2,6 vezes), enquanto **no
algoritmo genético o efeito é pequeno** (1,15 a 1,21 vezes), como mostra a @fig:chaves. A razão é estrutural: a solução
do algoritmo genético já percorre cerca de um terço das células, pelo que não sobra nenhuma zona afastada do caminho
onde esconder uma chave. A correlação de Spearman (1904) entre o rácio do desvio e o comprimento relativo da solução é
forte e negativa em todas as dimensões (ρ entre −0,77 e −0,84).

![Rácio entre o número de passos com e sem chaves (2 portas, estratégia `MaxDetour`), por gerador e dimensão (média ± desvio-padrão).](../../Experiments/results/plots/lockkey_detour_ratio.png){#fig:chaves width=82%}

O *Recursive Backtracker* produz os maiores desvios absolutos (323 passos em 30×30, contra 43–52 no algoritmo
genético), porque os seus ramos sem saída são longos e a estratégia `MaxDetour` coloca a chave no fundo de um deles; o
desvio aumenta com a profundidade média dos becos (ρ entre 0,43 e 0,54). Quanto ao custo computacional, o
`KeyDoorSolver` explora cerca de 44 % do espaço de estados (células × 2<sup>2</sup> combinações de chaves) em todas as
dimensões, resolvendo cada puzzle de 30×30 em 0,2–0,3 ms, enquanto a colocação das portas demora cerca de 5 ms. O
espaço de estados cresce com 2<sup>k</sup>, mas, com poucas portas, o custo é desprezável.

Do ponto de vista do *design*, as portas e chaves são uma forma económica de alongar e tornar mais complexos os
labirintos construtivos, sobretudo os do *Recursive Backtracker*. Nos labirintos do algoritmo genético, que já são
longos e sinuosos, quase não acrescentam percurso, servindo sobretudo para impor uma ordem ao jogador.

## 7.6 Guardas (R10)

A @tbl:guardas resume a simulação com 2 guardas e um jogador automático que segue o caminho ótimo sem reagir aos
guardas. A experiência mede, portanto, a exposição do caminho ótimo às patrulhas — o perigo para um jogador que ignora a
ameaça —, e não o risco para um jogador real.

| 30×30 | Passos do jogador | Taxa de captura | Vezes visto | Distância mínima a um guarda |
|---|---|---|---|---|
| *Rec. Backtracker* | 238 ± 76 | 27 % | 0,23 ± 0,43 | 2,6 ± 2,7 |
| Prim aleatório | 67 ± 7 | 17 % | 0,20 ± 0,41 | 5,3 ± 4,7 |
| Kruskal aleatório | 93 ± 17 | 20 % | 0,13 ± 0,35 | 3,7 ± 3,4 |
| *Rec. Division* | 119 ± 29 | 27 % | 0,20 ± 0,41 | 3,0 ± 3,0 |
| AG (*SolutionLength*) | 304 ± 13 | 93 % | 0,67 ± 0,61 | 0,1 ± 0,4 |
| AG (*Complexity*) | 297 ± 15 | 90 % | 0,67 ± 0,55 | 0,17 ± 0,53 |
| AG (*Engagement*) | 262 ± 27 | 83 % | 0,67 ± 0,55 | 0,4 ± 1,0 |

Table: Simulação de 2 guardas com um jogador automático que segue o caminho ótimo (30×30). {#tbl:guardas}

Os mesmos 2 guardas são muito mais perigosos nos labirintos do algoritmo genético: a taxa de captura é de 83–93 % em
30×30, contra 17–27 % nos construtivos (em 10×10 a diferença é menor: 93–100 % contra 57–77 %). Nos construtivos, a
taxa de captura diminui com a dimensão (66 %, 34 % e 23 % em média), porque o número de guardas é fixo e a sua
densidade diminui; no algoritmo genético mantém-se elevada (97 %, 96 % e 89 %), porque o comprimento da solução cresce
com a área do labirinto. Dentro de cada dimensão, a captura está correlacionada com o comprimento do percurso (ρ entre
0,41 e 0,61).

O comprimento do percurso não explica, contudo, todas as diferenças. Em 30×30, o *Recursive Backtracker* e o algoritmo
genético com *Engagement* têm soluções de comprimento relativo semelhante (0,27 e 0,29), mas taxas de captura de 27 % e
83 %, respetivamente. Uma explicação possível é o número de decisões no caminho (22 no *Recursive Backtracker* e 114 no
algoritmo genético): no primeiro, as zonas laterais onde os guardas patrulham ligam-se ao caminho por poucas
interseções, enquanto no segundo o caminho toca quase todas. Trata-se apenas de uma hipótese, uma vez que, dentro dos
construtivos, as correlações com a estrutura são fracas (ρ ≈ 0,1); a sua confirmação exigiria medir diretamente a
sobreposição entre as rotas dos guardas e o caminho.

Observou-se ainda que 32 % das capturas ocorrem sem que o guarda tenha visto o jogador. Trata-se de encontros em
esquinas e interseções, uma vez que a visão só funciona ao longo de corredores retos. Em 12 % das tentativas sem
captura, o jogador foi visto mas escapou, por ser duas vezes mais rápido. A perseguição tem, portanto, um papel menor do
que a patrulha. Do ponto de vista do *design*, estes resultados indicam que o número de guardas não deve ser fixo por
nível, devendo depender do gerador e do comprimento da solução (por exemplo, um número de guardas proporcional ao
número de células do caminho); caso contrário, o mesmo nível torna-se muito mais difícil com o algoritmo genético.

## 7.7 Limitações da avaliação experimental

A avaliação experimental tem várias limitações. As experiências usaram apenas labirintos perfeitos, pelo que falta
repeti-las com *braiding* para comparar os algoritmos de resolução na presença de caminhos alternativos, caso em que a
DFS deixa de ser ótima. A experiência com guardas usa um jogador automático que não reage ao perigo; um agente que
evitasse os guardas (por exemplo, um A\* com custo adicional junto das patrulhas) daria uma medida de dificuldade mais
próxima de um jogador real. A pontuação de dificuldade usa apenas a estrutura do labirinto e ignora as portas e os
guardas, embora as Secções 7.5 e 7.6 mostrem que o efeito destas mecânicas depende muito do gerador. O orçamento do
algoritmo genético (40 indivíduos × 80 gerações) é insuficiente para 30×30, pelo que seria útil um estudo de
sensibilidade à dimensão da população e ao número de gerações. Por fim, os pesos da pontuação de dificuldade e das
funções de *fitness* foram definidos manualmente e não foram calibrados com dados de jogadores.

# 8. Avaliação com jogadores

Este capítulo apresenta um **estudo piloto com dois participantes**. Como o protocolo prevê entre 4 e 12 participantes,
os resultados servem para validar o protocolo e a ferramenta e para obter primeiras indicações, mas **não permitem
generalizações**. Todos os resultados apresentados são descritivos.

## 8.1 Questões de investigação

Os testes procuram verificar se as medidas estruturais e o modelo de dificuldade correspondem à experiência real de
navegação, através de quatro questões de investigação:

- **Q1:** a dificuldade percebida acompanha os níveis e a pontuação de dificuldade?
- **Q2:** os jogadores distinguem os labirintos produzidos pelos diferentes geradores?
- **Q3:** as medidas objetivas de navegação acompanham a perceção dos jogadores?
- **Q4:** as portas, os guardas e a dificuldade adaptativa melhoram a experiência de jogo?

O protocolo completo encontra-se no ficheiro `docs/playtests/PROTOCOLO.md` do repositório.

## 8.2 Método

Foi usado um desenho **intra-sujeitos**, no qual cada participante joga um labirinto de treino e, em seguida, três
blocos: o bloco A, com os labirintos de quatro geradores em 20×20, sem portas nem guardas; o bloco B, com os níveis
Fácil, Médio e Difícil; e o bloco C, com três labirintos com dificuldade adaptativa. Dentro dos blocos A e B, a ordem
das condições segue quadrados latinos de Williams (1949), indexados pelo número do participante, o que equilibra a
posição de cada condição e o efeito de transporte de primeira ordem. As sementes variam com o participante, para que as
conclusões digam respeito ao gerador e não a um labirinto concreto. É permitida uma tentativa por labirinto, com um
limite de 5 minutos; ser apanhado por um guarda termina a tentativa.

As **medidas objetivas** são registadas automaticamente: tempo, movimentos, eficiência (passos ótimos / passos dados),
entradas em becos, recuos, chaves recolhidas, tentativas de atravessar portas trancadas e número de vezes que o jogador
foi visto por um guarda. As **medidas subjetivas** são recolhidas após cada labirinto, através de cinco itens numa
escala de Likert (1932) de 1 a 5 (dificuldade, gosto, sentir-se perdido, frustração e vontade de repetir), e no final da
sessão, através de um questionário sobre a experiência prévia, a opinião sobre as mecânicas e o labirinto preferido.

A aplicação conduz a sessão (`Playtesting/`, `UI/MazeApp.Playtest.cs`), aplica o limite de tempo, apresenta os
questionários e oculta os nomes dos geradores e as métricas. Os dados são gravados em três ficheiros em
`Experiments/playtests/` (tentativas, respostas por labirinto e questionário final) e analisados de forma descritiva
(médias ± desvio-padrão e correlações de Spearman) com o *script* `Experiments/analyze_playtests.py`, excluindo o
labirinto de treino. As sessões de ensaio realizadas pelos autores para testar a ferramenta foram eliminadas e não
integram os dados.

## 8.3 Participantes

Participaram duas pessoas (P01 e P02), no dia 3 de dezembro de 2026. Ambas jogam videojogos com pouca frequência (2 numa
escala de 1 a 5) e têm pouca experiência com labirintos ou *puzzles* (3 e 2, respetivamente). A @tbl:participantes
descreve as sessões. O participante P01 realizou a sessão sem o bloco C, pelo que só existem dados de dificuldade
adaptativa do P02. No total, foram analisadas 17 tentativas. Nenhum participante deixou comentários escritos.

| Participante | Blocos jogados | Labirintos analisados | Ordem no bloco A | Ordem no bloco B |
|---|---|---|---|---|
| P01 | treino, A, B | 7 | Backtracker, Prim, AG, Rec. Division | Fácil, Médio, Difícil |
| P02 | treino, A, B, C | 10 | Prim, Rec. Division, Backtracker, AG | Médio, Difícil, Fácil |

Table: Participantes do estudo piloto e ordem das condições. {#tbl:participantes}

## 8.4 Resultados

A @tbl:playtests resume os resultados por condição (média dos dois participantes; o bloco C inclui três tentativas de
um único participante) e a @fig:pt-blocos apresenta a sua distribuição. O tempo corresponde à média das tentativas
concluídas.

| Condição | Pontuação de dificuldade | Saída encontrada | Tempo (s) | Dificuldade percebida | Gosto | Perdido | Repetir |
|---|---|---|---|---|---|---|---|
| A: Prim | 0,58 | 2/2 | 25 | 2,0 | 2,5 | 1,5 | 2,5 |
| A: *Rec. Division* | 0,60 | 2/2 | 32 | 2,5 | 3,5 | 2,0 | 2,0 |
| A: *Rec. Backtracker* | 0,47 | 2/2 | 59 | 3,0 | 3,5 | 3,0 | 4,5 |
| A: AG (*Engagement*) | 0,67 | 2/2 | 88 | 3,5 | 3,5 | 3,5 | 3,0 |
| B: Fácil | 0,36 | 2/2 | 8 | 1,0 | 1,0 | 1,0 | 1,0 |
| B: Médio | 0,45 | 2/2 | 35 | 3,0 | 3,5 | 1,5 | 3,5 |
| B: Difícil | 0,69 | 0/2 | – | 5,0 | 4,5 | 4,5 | 4,0 |
| C: Adaptativo | 0,42 | 2/3 | 29 | 2,3 | 3,0 | 1,7 | 3,0 |

Table: Resultados do estudo piloto por condição (escalas de 1 a 5). {#tbl:playtests}

![Dificuldade percebida, gosto e tempo até à saída por condição, nos blocos A (geradores) e B (níveis). As caixas representam os dois participantes; o triângulo indica a média.](../../Experiments/playtests/analysis/pt_blocks.png){#fig:pt-blocos width=100%}

**Q1 — Níveis e pontuação de dificuldade.** Os dois participantes ordenaram os três níveis tal como o modelo prevê
(Fácil < Médio < Difícil, em sentido estrito): o nível Fácil obteve 1 e o Difícil 5 em ambos os casos. O nível Difícil
não foi, contudo, concluído por nenhum dos participantes: P01 foi apanhado por um guarda aos 163 s e P02 esgotou os 5
minutos. Com 30×30, 2 portas e 2 guardas, o percurso com chaves tem cerca de 280 passos, e ambos os participantes
recuaram entre 13 e 14 vezes, o que sugere que este nível é demasiado exigente para jogadores pouco experientes.
Considerando todas as tentativas, a dificuldade percebida acompanha a pontuação de dificuldade (ρ = +0,67, n = 17;
@fig:pt-score), mas acompanha ainda mais o comprimento da solução (ρ = +0,76) e, sobretudo, o tempo gasto (ρ = +0,90).

![Dificuldade percebida em função da pontuação de dificuldade do labirinto, para as 17 tentativas analisadas.](../../Experiments/playtests/analysis/pt_perceived_vs_score.png){#fig:pt-score width=62%}

**Q2 — Geradores.** Os participantes ordenaram os geradores por dificuldade como algoritmo genético (3,5) > *Recursive
Backtracker* (3,0) > *Recursive Division* (2,5) > Prim (2,0), que é exatamente a ordem do comprimento médio da solução
(149, 142, 65 e 42 células) e do tempo gasto. A pontuação de dificuldade ordena-os de outra forma, colocando o
*Recursive Backtracker* como o mais fácil (0,47) e o Prim e a *Recursive Division* acima dele (0,58 e 0,60). Para estes
dois participantes, confirma-se a intuição discutida na Secção 7.3: o *Recursive Backtracker* é mais difícil do que a
pontuação indica e o Prim mais fácil. Os becos sem saída quase não enganaram os jogadores: em 17 tentativas houve apenas
8 entradas em becos, em labirintos com um total de 1 599 becos; no Prim, com 138 becos por labirinto, nenhum dos
participantes entrou num único beco. Com a vista de cima, os becos são visíveis à distância e facilmente evitados, pelo
que a componente da pontuação que premeia os becos (15 %) não se traduz em dificuldade. Quanto às preferências, o
labirinto preferido foi o do algoritmo genético para P01 e o do *Recursive Backtracker* para P02, os dois geradores com
soluções mais longas; o Prim obteve o menor gosto do bloco (2,5) e o *Recursive Backtracker* a maior vontade de repetir
(4,5).

**Q3 — Medidas objetivas e perceção.** A eficiência no bloco A foi muito elevada (entre 0,87 e 1,0): com o labirinto
inteiramente visível, os jogadores seguem quase o caminho ótimo nos labirintos sem portas. A sensação de estar perdido
acompanha os recuos (ρ = +0,50), mas não as entradas em becos (ρ = +0,14), que quase não ocorreram. O gosto aumentou com
a dificuldade percebida (ρ = +0,83): os labirintos mais fáceis foram os menos apreciados, tendo o nível Fácil obtido 1
de gosto em ambos os casos. A frustração também aumentou com a dificuldade (ρ = +0,65), embora menos.

**Q4 — Portas, guardas e dificuldade adaptativa.** No questionário final, as portas e chaves obtiveram uma média de 4
(respostas 5 e 3) e os guardas de 4,5 (respostas 5 e 4); ambos os participantes atribuíram 5 à experiência global. No
bloco de dificuldade adaptativa, jogado apenas por P02, o nível passou de 0,25 para 0,31 após um labirinto concluído com
eficiência de 0,78 mas a um ritmo lento (+0,06) e desceu para 0,19 quando o jogador foi apanhado por um guarda (−0,12),
como mostra a @fig:pt-adapt. Os três labirintos ficaram entre os níveis Fácil e Médio, e P02 atribuiu 3 à afirmação «a
dificuldade ajustou-se bem». Com apenas três labirintos e passos de 0,06–0,12, o nível quase não se afasta do ponto de
partida; seriam necessários mais labirintos ou um passo maior para que o ajuste se tornasse percetível.

![Evolução do nível adaptativo (à esquerda) e da dificuldade percebida (à direita) nos três labirintos do bloco C, jogado pelo participante P02.](../../Experiments/playtests/analysis/pt_adaptive.png){#fig:pt-adapt width=80%}

## 8.5 Limitações do estudo

A principal limitação é o número de participantes: com apenas dois, as médias, as ordenações e as correlações podem
alterar-se com mais pessoas. As correlações juntam 17 tentativas de duas pessoas, que não são independentes, e não
foram realizados testes estatísticos. O contrabalançamento ficou incompleto — no bloco A foram usadas 2 das 4 ordens
previstas e no bloco B 2 das 6 —, pelo que os efeitos de ordem não estão equilibrados. Os dados de dificuldade
adaptativa provêm de um único participante e não são suficientes para avaliar a regra. Os dois participantes têm um
perfil semelhante (pouca experiência em jogos), que não representa jogadores mais experientes. Por fim, o próprio
desenho tem limitações, descritas no protocolo: a vista de cima mostra o labirinto inteiro, a ordem dos blocos é fixa,
o bloco B varia vários fatores em simultâneo, cada conceito é medido com um único item e o investigador está presente
durante o jogo.

# 9. Discussão

## 9.1 Geração construtiva ou baseada em pesquisa?

Os resultados evidenciam um compromisso claro entre **velocidade e variedade**, de um lado, e **controlo**, do outro.
Os geradores construtivos produzem um labirinto de 30×30 em menos de 0,2 ms e, no seu conjunto, cobrem regiões muito
diferentes do espaço de labirintos: o *Recursive Backtracker* produz corredores longos e poucos becos, o Prim e o
Kruskal muitos becos curtos e caminhos quase retos, e a *Recursive Division* uma estrutura em caixas com
estrangulamentos (Secção 7.3). A desvantagem é que o *designer* apenas escolhe o algoritmo: não pode pedir, por exemplo,
«uma solução longa **e** muitos becos», porque nenhum construtivo produz essa combinação.

O algoritmo genético consegue precisamente isso. Com as funções *SolutionLength* e *Complexity*, atinge regiões do
espaço de expressividade que nenhum construtivo alcança, e a variância das métricas é muito menor, o que torna o
resultado previsível. O preço é duplo: um tempo de geração cerca de quatro ordens de grandeza superior (cerca de 1,3 s
em 30×30) e uma menor variedade dentro de cada objetivo. Na prática, o algoritmo genético é adequado para gerar níveis
antes do jogo ou durante um ecrã de carregamento, enquanto, durante o jogo, um gerador construtivo com
*generate-and-test* (Secção 6.4) constitui a escolha mais razoável.

## 9.2 O papel da representação e da função de *fitness*

Dois resultados relativos ao algoritmo genético merecem destaque. O primeiro é que **a representação impõe um viés**.
A representação indireta garante labirintos válidos sem reparação, mas, como a população inicial é constituída por
labirintos de Kruskal, o algoritmo genético herda essa textura. Com a função *Engagement*, que premeia becos profundos,
o algoritmo não chega, em 30×30, às estruturas de corredores longos que o *Recursive Backtracker* produz de imediato.
Garantir a validade por construção restringiu, na prática, a região do espaço que a pesquisa explora a partir do ponto
de partida, um efeito descrito na literatura de SBPCG (Togelius et al., 2011).

O segundo é que **a forma da função de *fitness* importa tanto como o objetivo**. Objetivos simples, como
*SolutionLength*, otimizam-se facilmente, mas produzem labirintos pouco interessantes (em «serpentina»). Objetivos
compostos exigem normalizações bem escolhidas: em 10×10, a função *Complexity* satura em cerca de 1,0 a meio da pesquisa
e, a partir desse momento, deixa de distinguir os indivíduos. Em 20×20 e 30×30, nenhuma variante convergiu em 80
gerações, pelo que as conclusões sobre o algoritmo genético nessas dimensões dependem do orçamento escolhido.

## 9.3 Estrutura, heurísticas e algoritmos de resolução

A comparação dos algoritmos de resolução confirma a teoria e acrescenta uma observação relevante para jogos. A BFS e o
Dijkstra expandem os mesmos nós, pagando o Dijkstra apenas o custo do *heap*. O A\* é ótimo, mas a sua vantagem depende
do labirinto: explora 29 % dos nós da BFS nos labirintos do Prim e 98 % nos do algoritmo genético (Secção 7.4). A
heurística de Manhattan é informativa quando o caminho real se assemelha à linha reta (tortuosidade baixa) e enganadora
quando o labirinto foi otimizado para caminhos longos e sinuosos. De modo geral, os labirintos «difíceis» segundo as
métricas estruturais são também aqueles que tornam inútil a heurística mais simples, o que sugere que o desempenho do
A\* pode, ele próprio, ser usado como métrica de dificuldade.

## 9.4 Interação entre as mecânicas de jogo e o gerador

As Secções 7.5 e 7.6 mostram que o efeito das portas e dos guardas depende muito do gerador. As chaves mais do que
duplicam o percurso nos labirintos construtivos, mas acrescentam apenas 15–21 % nos do algoritmo genético, porque nestes
a solução já percorre um terço do labirinto e não há onde esconder uma chave longe dela. Os mesmos dois guardas apanham
um jogador que os ignora em 83–93 % dos labirintos do algoritmo genético e em 17–27 % dos labirintos construtivos
(30×30). A consequência para o *design* é que **a dificuldade não pode ser calculada apenas a partir da estrutura**, nem
com um número fixo de portas ou de guardas por nível: um nível «Difícil» com dois guardas é muito mais difícil se o
labirinto for gerado pelo algoritmo genético. A pontuação de dificuldade deveria, por isso, incluir o desvio imposto
pelas chaves e a exposição às patrulhas, e o número de guardas deveria depender do comprimento da solução.

## 9.5 Modelo de dificuldade e experiência dos jogadores

A pontuação de dificuldade (Secção 6.2) classifica o algoritmo genético como o gerador mais difícil e o *Recursive
Backtracker* como o mais fácil, porque premeia decisões e becos. No entanto, os corredores longos e os becos profundos
do *Recursive Backtracker* podem ser difíceis para um jogador humano, e a vista de cima, que mostra o labirinto
inteiro, favorece o planeamento e pode tornar os labirintos com muitas escolhas mais fáceis do que as métricas sugerem.

O estudo piloto (Capítulo 8), com apenas dois participantes, fornece as primeiras indicações. Em primeiro lugar, **os
níveis funcionam**: os dois participantes ordenaram os níveis Fácil < Médio < Difícil exatamente como o modelo prevê,
embora o nível Difícil não tenha sido concluído por nenhum deles, o que sugere que é demasiado exigente para jogadores
pouco experientes. Em segundo lugar, **entre geradores, a perceção seguiu o comprimento da solução e não a
pontuação**: a ordem percebida (algoritmo genético > *Recursive Backtracker* > *Recursive Division* > Prim) coincide
com a do comprimento da solução e do tempo gasto, enquanto a pontuação coloca o *Recursive Backtracker* em último lugar.
Em terceiro lugar, **os becos quase não pesaram**: com a vista de cima, os jogadores viram os becos e evitaram-nos,
tendo ocorrido apenas 8 entradas em becos em 17 tentativas. A componente da pontuação que premeia os becos e as decisões
(35 %) mede armadilhas que, nesta vista, quase não funcionam como tal; numa vista na primeira pessoa, o resultado seria
provavelmente diferente.

Se estas indicações se confirmarem com mais participantes, a pontuação deverá atribuir mais peso ao comprimento da
solução e menos aos becos, ou ser calibrada separadamente para cada tipo de vista. Com dois participantes, trata-se de
uma hipótese e não de uma conclusão; por isso, as afirmações deste relatório sobre «dificuldade» referem-se sobretudo
à dificuldade *estrutural* medida pela pontuação.

## 9.6 Limitações

As principais limitações do trabalho são as seguintes:

- **Labirintos perfeitos.** A maioria das experiências usou labirintos sem ciclos, pelo que a DFS foi sempre ótima e o
  efeito do *braiding* nos algoritmos de resolução ficou por medir.
- **Orçamento do algoritmo genético.** Com 40 indivíduos e 80 gerações, o algoritmo não convergiu em 20×20 e 30×30, e os
  parâmetros não foram afinados através de um estudo de sensibilidade.
- **Pesos definidos manualmente.** A pontuação de dificuldade, as funções de *fitness* e a dificuldade adaptativa usam
  pesos e limiares escolhidos pelos autores, ainda não calibrados com dados de jogadores.
- **Simulação dos guardas.** O jogador automático não reage ao perigo, pelo que mede a exposição do caminho e não o
  risco para um jogador real.
- **Métrica de diversidade.** A distância de Hamming entre paredes não distingue os geradores (≈ 0,5 para todos), pelo
  que a diversidade foi avaliada sobretudo no espaço das métricas.
- **Avaliação com jogadores muito limitada.** Esta é a limitação principal. O estudo piloto teve dois participantes com
  perfil semelhante, o contrabalançamento ficou incompleto e a dificuldade adaptativa só foi jogada por um deles. Os
  resultados do Capítulo 8 constituem indicações e não conclusões.

# 10. Conclusões e trabalho futuro

## 10.1 Conclusões

Foi desenvolvido em Unity/C# um sistema completo de geração, resolução e avaliação de labirintos, que cumpre os
requisitos obrigatórios R01 a R08 e as extensões R09 a R11. A extensão avançada R12 foi cumprida através de uma
ferramenta de testes integrada no jogo, de um protocolo experimental e de um estudo piloto com dois participantes. As
principais conclusões da avaliação são as seguintes:

1. **Os geradores construtivos são rápidos e variados, mas cada um tem um viés forte e fixo.** O algoritmo escolhido
   determina o tipo de labirinto: corredores longos (*Recursive Backtracker*), muitas escolhas curtas (Prim e Kruskal)
   ou estrutura em caixas (*Recursive Division*).
2. **O algoritmo genético oferece controlo sobre as propriedades do labirinto**, alcançando combinações que nenhum
   construtivo produz, a um custo temporal muito superior e com menor variedade. A representação indireta garante a
   validade dos labirintos, mas herda o viés do Kruskal.
3. **O desempenho do A\* depende da estrutura do labirinto**: quanto mais tortuoso o caminho, menos útil é a heurística
   de Manhattan.
4. **As mecânicas de jogo interagem com o gerador**: as chaves pouco acrescentam nos labirintos do algoritmo genético e
   os guardas são muito mais perigosos nestes. A dificuldade deve, por isso, ser avaliada sobre o conteúdo completo e
   não apenas sobre a estrutura.
5. **O estudo piloto sugere que o modelo de dificuldade é adequado para distinguir níveis, mas não geradores.** Os dois
   participantes ordenaram os níveis como previsto, mas, entre geradores, seguiram o comprimento da solução e não a
   pontuação, e os becos quase não contaram com a vista de cima. Estas indicações carecem de confirmação com mais
   participantes.

## 10.2 Trabalho futuro

Como trabalho futuro, propõe-se:

- **alargar os testes com jogadores** a pelo menos 12 participantes, completando o contrabalançamento, e usar os dados
  para **calibrar o modelo de dificuldade** — por exemplo, ajustando os pesos da pontuação por regressão sobre a
  dificuldade percebida e incluindo nela as portas e os guardas —, revendo também o nível Difícil e o passo da
  dificuldade adaptativa, que no estudo piloto se revelaram, respetivamente, demasiado exigente e demasiado lento;
- **explorar outros métodos de pesquisa**, como o *simulated annealing* e, sobretudo, algoritmos de
  qualidade-diversidade como o MAP-Elites (Mouret & Clune, 2015), que procuram labirintos simultaneamente bons e
  diferentes, respondendo diretamente à falta de variedade do algoritmo genético;
- **estudar a sensibilidade do algoritmo genético** à dimensão da população, ao número de gerações e à mutação, e
  experimentar outras representações (por exemplo, pesos aplicados a um *Recursive Backtracker*) para evitar o viés do
  Kruskal;
- **repetir as experiências com *braiding***, para comparar os algoritmos de resolução em labirintos com caminhos
  alternativos;
- **desenvolver um jogador simulado mais realista** para a avaliação dos guardas, que evite as patrulhas (por exemplo,
  um A\* com custo adicional junto dos guardas), e tornar o número de guardas dependente do comprimento da solução;
- **acrescentar o algoritmo de Wilson**, para comparar os geradores com um gerador sem viés, e usar o algoritmo de
  pontes de Tarjan (1974) na colocação das portas em labirintos grandes;
- **melhorar a experiência de jogo**, com uma vista na primeira pessoa (como no tutorial da Catlike Coding), um
  minimapa e a regeneração do labirinto durante o jogo, repetindo os testes com jogadores nessa configuração.

# Referências {.unnumbered .referencias}

Buck, J. (2011, 7 de fevereiro). *Maze generation: Algorithm recap* [Publicação em blogue]. The Buckblog.
https://weblog.jamisbuck.org/2011/2/7/maze-generation-algorithm-recap.html

Buck, J. (2015). *Mazes for programmers: Code your own twisty little passages*. Pragmatic Bookshelf.

Catlike Coding. (s.d.). *Maze* [Tutorial de Unity]. https://catlikecoding.com/unity/tutorials/maze/

Csikszentmihalyi, M. (1990). *Flow: The psychology of optimal experience*. Harper & Row.

Dijkstra, E. W. (1959). A note on two problems in connexion with graphs. *Numerische Mathematik*, *1*, 269–271.

Dormans, J. (2010). Adventures in level design: Generating missions and spaces for action adventure games. Em
*Proceedings of the 2010 Workshop on Procedural Content Generation in Games* (PCGames '10). ACM.

Dormans, J., & Bakkes, S. (2011). Generating missions and spaces for adaptable play experiences. *IEEE Transactions on
Computational Intelligence and AI in Games*, *3*(3), 216–228.

Goldberg, D. E. (1989). *Genetic algorithms in search, optimization, and machine learning*. Addison-Wesley.

Hart, P. E., Nilsson, N. J., & Raphael, B. (1968). A formal basis for the heuristic determination of minimum cost
paths. *IEEE Transactions on Systems Science and Cybernetics*, *4*(2), 100–107.

Hunicke, R. (2005). The case for dynamic difficulty adjustment in games. Em *Proceedings of the 2005 ACM SIGCHI
International Conference on Advances in Computer Entertainment Technology* (ACE '05) (pp. 429–433). ACM.

Kruskal, J. B. (1956). On the shortest spanning subtree of a graph and the traveling salesman problem. *Proceedings of
the American Mathematical Society*, *7*(1), 48–50.

Likert, R. (1932). A technique for the measurement of attitudes. *Archives of Psychology*, *22*(140), 1–55.

Millington, I., & Funge, J. (2009). *Artificial intelligence for games* (2.ª ed.). Morgan Kaufmann.

Mouret, J.-B., & Clune, J. (2015). *Illuminating search spaces by mapping elites* (arXiv:1504.04909). arXiv.

Prim, R. C. (1957). Shortest connection networks and some generalizations. *Bell System Technical Journal*, *36*(6),
1389–1401.

Russell, S., & Norvig, P. (2020). *Artificial intelligence: A modern approach* (4.ª ed.). Pearson.

Shaker, N., Togelius, J., & Nelson, M. J. (2016). *Procedural content generation in games*. Springer.

Smith, G., & Whitehead, J. (2010). Analyzing the expressive range of a level generator. Em *Proceedings of the 2010
Workshop on Procedural Content Generation in Games* (PCGames '10). ACM.

Spearman, C. (1904). The proof and measurement of association between two things. *The American Journal of
Psychology*, *15*(1), 72–101.

Tarjan, R. E. (1974). A note on finding the bridges of a graph. *Information Processing Letters*, *2*(6), 160–161.

Togelius, J., Yannakakis, G. N., Stanley, K. O., & Browne, C. (2011). Search-based procedural content generation: A
taxonomy and survey. *IEEE Transactions on Computational Intelligence and AI in Games*, *3*(3), 172–186.

Williams, E. J. (1949). Experimental designs balanced for the estimation of residual effects of treatments.
*Australian Journal of Scientific Research, Series A*, *2*(3), 149–168.

Wilson, D. B. (1996). Generating random spanning trees more quickly than the cover time. Em *Proceedings of the 28th
Annual ACM Symposium on Theory of Computing* (STOC '96) (pp. 296–303). ACM.

Yannakakis, G. N., & Togelius, J. (2011). Experience-driven procedural content generation. *IEEE Transactions on
Affective Computing*, *2*(3), 147–161.

Yannakakis, G. N., & Togelius, J. (2018). *Artificial intelligence and games*. Springer.

# Apêndice A — Reprodução dos resultados {.unnumbered .apendice}

Todo o código, os dados e os *scripts* de análise encontram-se no repositório do projeto. Os resultados apresentados
podem ser reproduzidos da seguinte forma:

1. **Experiências (Capítulo 7).** No Unity, executar a bateria de experiências a partir do painel da aplicação ou da
   janela **Tools ▸ Maze PCG ▸ Experiências**. Os ficheiros CSV (`generation.csv`, `solving.csv`, `diversity.csv`,
   `ga_convergence.csv`, `lock_key.csv` e `npc.csv`) são gravados em `Experiments/results/`.
2. **Análise.** Executar `python Experiments/analyze.py` (requer `pandas` e `matplotlib`), que produz as tabelas e os
   gráficos em `Experiments/results/plots/`.
3. **Testes com jogadores (Capítulo 8).** Conduzir as sessões a partir do painel «Teste com jogadores (R12)», seguindo
   `docs/playtests/PROTOCOLO.md`, e executar `python Experiments/analyze_playtests.py`, que produz as tabelas e os
   gráficos em `Experiments/playtests/analysis/`.
4. **Testes automáticos.** No Unity, abrir **Window ▸ General ▸ Test Runner** e executar os testes EditMode.
5. **Figuras e documento.** As figuras originais deste relatório (@fig:exemplos, @fig:fsm e @fig:explor) são produzidas por
   `docs/relatorio/figuras/make_figures.py`, e este documento é gerado em PDF por `docs/relatorio/pdf/build.sh`.

Como os geradores são determinísticos para cada semente (Secção 3.3), a repetição destes passos produz as mesmas
métricas; apenas os tempos de execução variam com a máquina.
