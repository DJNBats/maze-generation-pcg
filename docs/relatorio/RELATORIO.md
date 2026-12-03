# Relatório — Geração Procedural de Labirintos

*Inteligência Artificial para Jogos — 2026*

> **Rascunho dos capítulos 1 a 6**, escrito a partir do código em `Assets/Scripts` e dos resultados em
> `Experiments/results`. Rever, cortar e reescrever pelas vossas palavras antes da entrega, e acrescentar as figuras
> indicadas.

## 1. Introduction

### 1.1 Problema e motivação

A geração procedimental de conteúdo (*Procedural Content Generation*, PCG) é a criação algorítmica de conteúdo de
jogo — níveis, mapas, missões, objetos — com pouca ou nenhuma intervenção humana (Shaker, Togelius & Nelson, 2016).
Permite produzir variedade quase ilimitada, adaptar o conteúdo a cada jogador e reduzir o custo de produção, mas
levanta duas questões difíceis: **como controlar** o que é gerado e **como avaliar** se o resultado é bom.

Os labirintos são um caso de estudo clássico para estas questões. São simples de representar, existem dezenas de
algoritmos para os gerar e as suas propriedades (comprimento do caminho, becos sem saída, bifurcações) podem ser
medidas com exatidão. Ao mesmo tempo, aparecem em muitos géneros de jogos, de *roguelikes* a jogos de aventura e
*puzzle*, e a forma como um labirinto é gerado muda muito a experiência de quem o percorre: um labirinto com
corredores longos e poucos ramos é jogado de forma diferente de um labirinto com muitas escolhas curtas.

### 1.2 Objetivos

O objetivo do trabalho é desenvolver em Unity/C# um sistema que gera, resolve e avalia labirintos, e comparar
experimentalmente diferentes abordagens. Em concreto:

1. Implementar geradores **construtivos** e um gerador **baseado em pesquisa**, e analisar as diferenças entre os
   labirintos que produzem.
2. Garantir que todos os labirintos têm solução e gerá-los em várias dimensões.
3. Implementar agentes que resolvem os labirintos (BFS, A\* e outros) e comparar o seu desempenho.
4. Definir **métricas** da estrutura dos labirintos, uma **pontuação de dificuldade** e **funções de fitness** que
   guiem a pesquisa.
5. Avaliar os geradores e os solvers com experiências controladas (30 seeds por configuração).
6. Acrescentar mecânicas de jogo — portas e chaves, guardas (NPCs) e dificuldade adaptativa — e estudar como
   interagem com a estrutura dos labirintos.
7. Testar o jogo com jogadores para verificar se as medidas estruturais correspondem à experiência real. Foi feito um
   estudo piloto com 2 participantes (capítulo 8).

### 1.3 Contribuições

- Quatro geradores construtivos (Recursive Backtracker, Prim, Kruskal, Recursive Division) e um Algoritmo Genético com
  uma representação indireta em que qualquer genoma descodifica num labirinto válido e ligado.
- Um conjunto de métricas calculadas em tempo linear, uma pontuação de dificuldade e quatro funções de fitness.
- Quatro solvers (BFS, DFS, Dijkstra, A\*) instrumentados com as métricas pedidas, e um agente que resolve labirintos
  com portas e chaves por pesquisa no espaço (célula, chaves).
- Um gerador de puzzles de portas e chaves com solubilidade garantida, guardas controlados por uma máquina de estados
  com A\*, e níveis de dificuldade fixos e adaptativos.
- Uma avaliação experimental com 630 labirintos (7 variantes × 3 dimensões × 30 seeds), com análise de
  expressividade, comparação de solvers e o efeito das portas e dos guardas em cada gerador.
- Uma ferramenta de testes com jogadores integrada no jogo (sessão guiada, ordem contrabalançada, questionários) e o
  respetivo protocolo, e um estudo piloto com 2 participantes.

### 1.4 Estrutura do relatório

O capítulo 2 apresenta o enquadramento e o trabalho relacionado. O capítulo 3 descreve a arquitetura e a
representação do labirinto. Os capítulos 4 e 5 explicam os algoritmos de geração e de resolução, e o capítulo 6 a
modelação da dificuldade e das funções de fitness. O capítulo 7 apresenta a avaliação experimental e o capítulo 8 o
estudo piloto com jogadores. O capítulo 9 discute os resultados e as limitações, e o capítulo 10 conclui e propõe trabalho
futuro.

## 2. Background and Related Work

### 2.1 Geração procedimental de conteúdo

Yannakakis e Togelius (2018, cap. 4) organizam os métodos de PCG em várias famílias. Neste trabalho interessam duas:

- **Métodos construtivos** geram o conteúdo numa só passagem, com regras fixas, sem avaliar o resultado nem voltar
  atrás. São rápidos e previsíveis, por isso servem para gerar conteúdo durante o jogo, mas o controlo sobre o
  resultado é indireto: o designer escolhe o algoritmo e os parâmetros, não as propriedades finais.
- **Métodos baseados em pesquisa** (*search-based PCG*) tratam a geração como um problema de otimização: um algoritmo
  de pesquisa, muitas vezes evolucionário, procura no espaço de conteúdos candidatos guiado por uma função de
  avaliação (Togelius et al., 2011). As decisões centrais são a **representação** do conteúdo (direta ou indireta) e a
  **função de avaliação**. Dão mais controlo sobre as propriedades do resultado, mas são muito mais lentos.

Outras famílias, como gramáticas, autómatos celulares, ruído ou aprendizagem automática, ficaram fora do âmbito.

**Avaliação de geradores.** Mostrar alguns exemplos não chega para caracterizar um gerador. A **análise de
expressividade** (*expressive range*) de Smith e Whitehead (2010) gera muitos artefactos, mede cada um com métricas
escolhidas e representa a distribuição resultante, o que mostra que região do espaço o gerador cobre, com que viés e
com que variedade. Yannakakis e Togelius (2018, sec. 4.6) juntam a esta avaliação as abordagens centradas no jogador,
como questionários e testes de jogo, que medem a experiência e não só a estrutura.

**PCG orientada pela experiência.** Yannakakis e Togelius (2011) propõem gerar conteúdo em função de um modelo da
experiência do jogador. A dificuldade adaptativa (*dynamic difficulty adjustment*) é um caso simples desta ideia:
ajustar o desafio ao desempenho para manter o jogador num estado de *flow*, entre o tédio e a ansiedade
(Csikszentmihalyi, 1990; Hunicke, 2005).

### 2.2 Geração de labirintos

Um labirinto numa grelha corresponde a um grafo em que as células são vértices e as passagens são arestas. Um
labirinto **perfeito** — sem ciclos, com um único caminho entre quaisquer duas células — é uma **árvore de
cobertura** desse grafo, por isso os algoritmos de geração de labirintos são, na maioria, algoritmos de árvores de
cobertura aleatórias (Buck, 2015):

- **Recursive Backtracker** — uma pesquisa em profundidade aleatória.
- **Prim** e **Kruskal** aleatórios — versões aleatórias dos algoritmos de árvore de cobertura mínima (Prim, 1957;
  Kruskal, 1956).
- **Recursive Division** — em vez de escavar passagens, parte de uma sala vazia e acrescenta paredes.
- **Aldous-Broder** e **Wilson** — geram árvores de cobertura uniformes, isto é, todos os labirintos possíveis são
  igualmente prováveis (Wilson, 1996).

Cada algoritmo tem um **viés** característico, visível no comprimento dos corredores, na quantidade de becos e na
forma do caminho de solução. Buck (2011, 2015) descreve e visualiza estas diferenças, e o tutorial da Catlike Coding
mostra como construir e percorrer um labirinto em Unity. Os labirintos com ciclos obtêm-se removendo becos
(*braiding*) depois da geração.

### 2.3 Algoritmos de pesquisa

Encontrar o caminho num labirinto é um problema de pesquisa em grafos (Russell & Norvig, 2020). A **pesquisa em
largura** (BFS) é completa e ótima com custos uniformes; a **pesquisa em profundidade** (DFS) gasta menos memória em
muitos casos mas não garante o caminho mais curto quando há ciclos; o algoritmo de **Dijkstra** (1959) generaliza o
BFS para custos não uniformes; e o **A\*** (Hart, Nilsson & Raphael, 1968) usa uma heurística para orientar a pesquisa
e continua ótimo se a heurística for admissível. Numa grelha, a distância de Manhattan é a heurística habitual, mas
ignora as paredes, por isso a sua utilidade depende da estrutura do labirinto.

### 2.4 Mecânicas de jogo e agentes

**Portas e chaves.** Os puzzles de portas e chaves são uma forma clássica de estruturar a exploração em jogos de
aventura. Dormans (2010) e Dormans e Bakkes (2011) geram estas estruturas com gramáticas, separando a missão (a
sequência de objetivos) do espaço onde ela acontece. Neste trabalho a abordagem é mais simples: as portas e as chaves
são colocadas sobre um labirinto já gerado, com uma garantia de solubilidade por construção.

**NPCs.** O comportamento de personagens não jogáveis é muitas vezes modelado com **máquinas de estados finitas**,
que são simples, previsíveis e fáceis de depurar, combinadas com algoritmos de pesquisa de caminhos como o A\* para a
navegação (Millington & Funge, 2009).

### 2.5 Algoritmos genéticos

Os algoritmos genéticos (Goldberg, 1989) mantêm uma população de soluções candidatas, codificadas como genomas, e
fazem-na evoluir com seleção, recombinação (*crossover*) e mutação, guiados por uma função de fitness. Em PCG, a
escolha da representação é crítica: uma representação direta pode gerar muitos indivíduos inválidos, que precisam de
reparação ou penalização, enquanto uma representação indireta pode garantir a validade por construção mas restringe
o espaço de procura (Togelius et al., 2011). O capítulo 4 mostra as duas faces desta escolha.

## 3. System Design

### 3.1 Arquitetura

O sistema está dividido em camadas. A lógica (gerar, resolver, medir, modelar a dificuldade) é C# puro, sem
`MonoBehaviour`. Só as camadas de apresentação usam a API do Unity:

| Camada | Módulos (`Assets/Scripts/`) | Responsabilidade |
|---|---|---|
| Representação | `Core/` | `MazeGrid`, interfaces `IMazeGenerator` e `IMazeSolver`, Union-Find, heap binário |
| Lógica | `Generation/`, `Solving/`, `Metrics/`, `Difficulty/`, `Puzzles/`, `Npcs/`, `Playtesting/` | geradores, solvers, métricas, níveis de dificuldade, portas e chaves, guardas, sessões de teste |
| Avaliação | `Experiments/`, `Editor/` | bateria de experiências com exportação para CSV; janela do Editor |
| Apresentação | `Visualization/`, `Gameplay/`, `UI/` | desenho do labirinto, jogador e guardas, painel da aplicação |

Esta separação tem três vantagens:
- **Testes:** a lógica corre nos testes EditMode (NUnit) sem cena nem Play. Há 74 testes, que verificam por exemplo
  que os labirintos são perfeitos e solúveis, que os solvers são ótimos, que os puzzles têm solução e que a ordem das
  sessões de teste é contrabalançada.
- **Desempenho:** a geração e as experiências correm numa *thread* separada (`Task.Run`) sem bloquear a interface,
  o que só é possível porque não tocam em objetos do Unity.
- **Reutilização:** o mesmo código serve o jogo, a janela de experiências e os testes. Por exemplo, a máquina de
  estados dos guardas é usada pelo jogo e pela simulação das experiências.

Há três *assembly definitions*:
- `MazePCG`: código do jogo.
- `MazePCG.Editor`: só no Editor.
- `MazePCG.Tests`: testes, só no Editor.

Isto isola a compilação e impede que o código de jogo dependa do Editor.

### 3.2 Representação do labirinto

O labirinto é uma grelha W×H de células, e cada célula guarda as suas quatro paredes numa máscara de 4 bits
(N = 1, E = 2, S = 4, W = 8). As células são indexadas por `y·W + x`. Abrir uma passagem (`Carve`) atualiza a parede
nas duas células, o que mantém a representação consistente. As paredes do contorno nunca são removidas.

Esta representação equivale a um grafo:
- **Vértices:** as células.
- **Arestas:** as passagens abertas. Há (W−1)·H + W·(H−1) paredes internas, ou seja, arestas possíveis.

Um **labirinto perfeito** (sem ciclos, com exatamente um caminho entre quaisquer duas células) é uma **árvore de
cobertura** desta grelha, com W·H − 1 passagens. Esta equivalência sustenta grande parte do projeto:
- Os geradores construtivos são algoritmos clássicos de árvores de cobertura.
- O genoma do GA é um peso por aresta.
- As métricas são propriedades de grafos (graus, distâncias, número ciclomático).

A alternativa considerada foi uma grelha de *tiles*, em que as paredes ocupam células inteiras, como no tutorial da
Catlike Coding. Foi rejeitada porque duplica a resolução e torna menos direta a ligação aos algoritmos de grafos.
A representação escolhida ocupa 1 byte por célula. Os solvers e as métricas usam `OpenNeighbourIndex`, que devolve o
índice do vizinho acessível sem criar objetos, para o tempo medido refletir o algoritmo e não o *garbage collector*.

A entrada e a saída fazem parte do labirinto (`Start` e `Exit`) e são escolhidas no pós-processamento (secção 4.7).

### 3.3 Determinismo e reprodutibilidade

As experiências exigem 30 seeds por configuração e resultados reproduzíveis. Por isso:
- Toda a aleatoriedade usa `System.Random(seed)`, uma instância por geração, e não `UnityEngine.Random`, que tem estado
  global e só pode ser usado na *main thread*.
- Os passos que se seguem à geração (*braiding*, entrada e saída, portas, guardas) usam seeds derivadas da original,
  por exemplo `seed·31 + 17`, para não dependerem da ordem das chamadas.
- O heap binário desempata por uma segunda chave e, por fim, pela ordem de inserção. Assim o Dijkstra e o A\* expandem
  sempre os mesmos nós.

O resultado é que a mesma seed dá sempre o mesmo labirinto, as mesmas métricas e a mesma resolução. A secção 7.2
confirma-o: duas execuções completas das experiências deram métricas idênticas e só os tempos mudaram.

### 3.4 Visualização e interface

- **Chão:** um único *quad* com uma textura de W×H píxeis (1 píxel por célula, filtragem *point*). Para colorir as
  células exploradas, o caminho ou o rasto do jogador basta escrever píxeis, sem criar milhares de objetos.
- **Paredes:** cubos combinados numa única *mesh* (`CombineMeshes`, índices de 32 bits), o que dá 1 *draw call*
  mesmo em 60×60.
- **Câmara:** ortográfica, vista de cima. É ajustada para o labirinto caber ao lado do painel.
- **Objetos de jogo:** o jogador é uma esfera; as chaves são losangos a rodar; as portas são blocos com a cor da
  chave; os guardas são cápsulas cuja cor indica o estado (patrulha, perseguição, busca, regresso).

A aplicação (`MazeApp`) é criada automaticamente ao abrir a cena (`RuntimeInitializeOnLoadMethod`), por isso a cena
não precisa de configuração. A interface é IMGUI: é escrita só em código, não precisa de *assets*, chega para um
painel de ferramentas e tem secções para:
- Geração, com os parâmetros de cada algoritmo e os níveis de dificuldade.
- Métricas, incluindo a curva de convergência do GA.
- Resolução, com animação dos solvers e comparação lado a lado.
- Jogo, incluindo a dificuldade adaptativa.
- Testes com jogadores.
- Experiências.

As experiências também podem correr numa janela do Editor (**Tools ▸ Maze PCG ▸ Experiências**), com barra de
progresso e cancelamento. O `ExperimentRunner` é um iterador que devolve o progresso, por isso serve as duas
interfaces. Os resultados vão para CSV e são analisados em Python (`Experiments/analyze.py`).

*Figura a acrescentar: captura da aplicação com um labirinto, o painel e a exploração do A\* animada.*

### 3.5 Requisitos e onde estão implementados

| Requisito | Implementação | Secção |
|---|---|---|
| R01 Geração construtiva e baseada em pesquisa | `Generation/Constructive`, `Generation/SearchBased` | 4 |
| R02 Várias dimensões | qualquer W×H entre 4 e 60; experiências em 10, 20 e 30 | 4, 7 |
| R03 Caminho garantido | árvores de cobertura; descodificação do GA | 4 |
| R04 BFS e A\* | `Solving/Solvers.cs` (e DFS e Dijkstra) | 5 |
| R05 Métricas | `Metrics/MazeMetrics.cs` | 6.1 |
| R06 Experiências | `Experiments/ExperimentRunner.cs` | 7 |
| R07 Função de fitness | `Generation/SearchBased/MazeFitness.cs` | 6.3 |
| R08 Interface | `UI/`, `Visualization/` | 3.4 |
| R09 Portas e chaves | `Puzzles/LockAndKey.cs` | 4.8, 5.6 |
| R10 NPCs | `Npcs/Guards.cs` | 4.8, 5.7 |
| R11 Dificuldade adaptativa | `Difficulty/Difficulty.cs` | 6.5 |
| R12 Testes com jogadores | `Playtesting/`, `UI/MazeApp.Playtest.cs` | 8 |

## 4. Maze Generation Algorithms

Seguindo a taxonomia de Yannakakis e Togelius (2018, cap. 4), foram implementadas duas famílias de geradores:
- **Construtivos:** geram o labirinto numa só passagem, sem avaliar o resultado.
- **Baseados em pesquisa:** um algoritmo de otimização procura no espaço de labirintos guiado por uma função de
  avaliação (Togelius et al., 2011).

Todos implementam a mesma interface: `Generate(width, height, seed)`.

### 4.1 Recursive Backtracker (DFS aleatório)

O algoritmo parte de uma célula aleatória e avança para um vizinho ainda não visitado, escolhido ao acaso, abrindo a
parede entre os dois. Quando a célula atual não tem vizinhos por visitar, recua (*backtrack*) até uma célula que
tenha. Termina quando todas as células foram visitadas.

A implementação é iterativa, com uma pilha explícita, para não esgotar a pilha de chamadas em labirintos grandes.
A complexidade é O(n) em tempo e em memória, sendo n o número de células.

**Viés:** como avança sempre o mais longe possível antes de recuar, cria **corredores longos e sinuosos com poucas
bifurcações**. Em 30×30 tem só 10 % de becos, um fator de ramificação de 1,11 e a solução mais tortuosa dos
construtivos (4,1). Os becos que existem são os mais profundos (2,5 células em média).

### 4.2 Prim aleatório

Usa a versão simplificada com "células de fronteira":
1. Uma célula aleatória entra no labirinto e os seus vizinhos passam a ser fronteira.
2. Em cada passo, uma célula de fronteira ao acaso é ligada a um vizinho que já está no labirinto.
3. Os vizinhos dessa célula entram na fronteira.

Ao contrário do Prim original (Prim, 1957), não há pesos: a escolha uniforme na fronteira faz o mesmo papel. A remoção
da fronteira troca o elemento escolhido com o último, o que custa O(1), e o algoritmo é O(n).

**Viés:** o labirinto cresce a partir de um centro, com **muitos ramos e becos curtos** (35 % de becos em 30×30).
O caminho entre cantos opostos é quase em linha reta (tortuosidade 1,15), por isso o desafio está nas muitas escolhas
locais e não no comprimento.

### 4.3 Kruskal aleatório

O algoritmo baralha todas as paredes internas e percorre-as por essa ordem. Cada parede é removida se ligar duas
regiões ainda separadas. A estrutura Union-Find (compressão de caminho e união por *rank*) responde a "estas duas
células já estão ligadas?" em tempo quase constante. A complexidade é O(E·α(n)), mais o baralhar.

**Viés:** textura parecida com a do Prim, mas mais homogénea, porque o labirinto cresce em muitos pontos ao mesmo
tempo: 30 % de becos e tortuosidade 1,6 em 30×30. O Kruskal é também a base do descodificador do GA (secção 4.5).

### 4.4 Recursive Division

É um algoritmo de "adicionar paredes":
1. Parte de uma sala sem paredes internas.
2. Divide-a com uma parede reta que tem uma única abertura.
3. Repete o mesmo em cada metade, até as regiões terem largura ou altura 1.

A orientação da parede corta a dimensão maior da região (ao acaso, se for quadrada), para evitar regiões muito
alongadas. Como cada parede tem exatamente uma abertura, o resultado continua a ser uma árvore de cobertura.
A implementação usa uma pilha explícita.

**Viés:** **paredes longas e retas** e uma estrutura hierárquica em "caixas", com estrangulamentos (as aberturas)
por onde o caminho tem de passar. É o gerador mais rápido (0,07 ms em 30×30), porque só faz trabalho proporcional ao
número de paredes colocadas.

### 4.5 Algoritmo Genético

**Representação.** A decisão mais importante foi a representação:
- **Direta:** um bit por parede. Produz facilmente labirintos desligados ou sem solução, e obrigaria a reparar ou
  penalizar esses indivíduos.
- **Indireta, escolhida:** o genoma é um vetor de pesos reais em [0, 1], um por parede interna (180, 760 e 1 740 genes
  em 10×10, 20×20 e 30×30).

A descodificação faz um Kruskal **pela ordem dos pesos**, ou seja, constrói a árvore de cobertura mínima. Depois abre
também as paredes que ficaram fechadas mas têm peso abaixo de um limiar (0,03), o que cria ciclos. Daqui resultam
três propriedades:
- **Todos os genomas são válidos.** Qualquer vetor de pesos dá um labirinto ligado, por isso R03 é garantido pela
  representação, sem reparação nem penalizações.
- **A população inicial são labirintos de Kruskal aleatório.** Pesos uniformes equivalem a uma ordem aleatória das
  paredes, por isso a pesquisa parte exatamente do gerador da secção 4.3. Isto explica que o GA herde a textura do
  Kruskal (secção 7.3).
- **Os operadores mantêm significado.** Mudar um peso altera a ordem dessa parede e só afeta a escolha dentro dos
  ciclos que ela fecha, uma mudança local.

**Operadores e parâmetros:**

| Componente | Escolha | Justificação |
|---|---|---|
| População e gerações | 40 indivíduos, até 80 gerações | até 3 200 avaliações, ~1,3 s em 30×30 |
| Seleção | torneio de tamanho 3 | pressão seletiva moderada e independente da escala da fitness |
| Crossover | 2 pontos, taxa 0,9 | as paredes estão ordenadas linha a linha, por isso um segmento contíguo do genoma é uma faixa de linhas vizinhas: preserva blocos espaciais |
| Mutação | gaussiana, 0,02 por gene, σ = 0,25, limitada a [0, 1] | altera em média 2 % dos pesos, ou seja, mudanças pequenas e locais |
| Elitismo | 2 indivíduos | a melhor fitness nunca piora |
| Paragem | 80 gerações ou 30 sem melhoria | evita gastar avaliações quando a pesquisa estagnou |

Cada avaliação descodifica o genoma (ordenação O(E log E)), calcula as métricas (O(n), secção 6.1) e aplica a função
de fitness (secção 6.3). O gerador regista a melhor fitness e a média de cada geração, que a interface mostra como
curva de convergência.

### 4.6 Comparação e justificação das escolhas

| Gerador | Família | Complexidade | Textura | Becos (30×30) | Tortuosidade (30×30) |
|---|---|---|---|---|---|
| Recursive Backtracker | construtivo, escavar | O(n) | corredores longos, poucos ramos | 10 % | 4,1 |
| Prim aleatório | construtivo, escavar | O(n) | radial, muitos becos curtos | 35 % | 1,15 |
| Kruskal aleatório | construtivo, escavar | O(E·α(n)) | homogénea, muitos becos curtos | 30 % | 1,6 |
| Recursive Division | construtivo, adicionar paredes | O(n) | paredes retas, "caixas" | 27 % | 2,05 |
| GA (3 fitness) | baseado em pesquisa | 3 200 × O(E log E) | depende da fitness | 26–30 % | 4,5–5,2 |

Os construtivos foram escolhidos para cobrir os dois extremos do enunciado:
- **Backtracker:** corredores longos.
- **Prim:** ramificação frequente.

A eles juntam-se o Kruskal, que é a base do GA, e uma família diferente ("adicionar paredes" em vez de "escavar"), a
Recursive Division. Nenhum gera árvores de cobertura uniformes; isso exigiria Aldous-Broder ou Wilson (Buck, 2015).
Cada um tem um viés próprio, e é precisamente essa diferença que a análise de expressividade da secção 7.3 mostra.

O GA dá **controlo**: produz labirintos que nenhum construtivo alcança, com soluções longas e muitos becos ao mesmo
tempo. O preço são cerca de 4 ordens de grandeza de tempo e menos variedade dentro de cada objetivo.

### 4.7 Pós-processamento

- **Braiding:** remove uma fração dos becos abrindo uma parede extra em cada um, de preferência para outro beco, o que
  elimina os dois. Cria ciclos e, portanto, caminhos alternativos, e é o principal botão para facilitar um labirinto.
- **Entrada e saída:** três estratégias.
  - Cantos opostos.
  - Saída na célula mais distante da entrada (um BFS).
  - Entrada e saída nos extremos do diâmetro: dois BFS, o que é exato em árvores; com ciclos é uma aproximação.

### 4.8 Conteúdo adicional: portas e chaves (R09) e guardas (R10)

**Portas e chaves.** O gerador (`LockKeyGenerator`) garante que o puzzle tem solução **por construção**:
1. Calcula o caminho mais curto da entrada à saída.
2. Escolhe como candidatas a porta as passagens do caminho que são **pontes**, isto é, passagens cuja remoção deixa a
   saída inalcançável. Testa cada uma com um BFS (O(L·n)), mais simples do que o algoritmo de pontes de Tarjan (1974)
   e suficiente para estas dimensões. Num labirinto perfeito todas as passagens são pontes; com *braiding*, só as
   pontes garantem que a porta não pode ser contornada.
3. Espalha as k portas ao longo do caminho, com alguma aleatoriedade.
4. Coloca a chave i na zona alcançável a partir da entrada com a porta i e as seguintes fechadas, de preferência na parte nova
   dessa zona (depois da porta i−1), para criar uma sequência. Com a estratégia `MaxDetour`, a chave fica entre os
   15 % de células mais afastadas do caminho.

Por indução, a chave i é sempre alcançável quando as portas 0…i−1 já estão abertas, por isso o puzzle tem solução.
O agente da secção 5.6 confirma-o: 630 em 630 nas experiências.

**Colocação dos guardas.** As rotas começam longe da entrada e umas das outras, por amostragem do ponto mais
distante:
- A distância mínima à entrada é max(4, d_max/4), em que d_max é a maior distância a partir da entrada.
- A âncora é escolhida ao acaso entre os 30 % de candidatos mais afastados da entrada e dos guardas já colocados.
- A rota de patrulha é um caminho de até 8 células a partir da âncora, que não atravessa portas fechadas.

## 5. Maze Solving Algorithms

### 5.1 Formulação

Resolver um labirinto é um problema de pesquisa em grafos (Russell & Norvig, 2020):
- **Estado:** a célula atual.
- **Ações:** mover para uma célula vizinha através de uma passagem aberta.
- **Custo:** 1 por passo.
- **Objetivo:** a saída.

Os quatro solvers partilham uma classe base que mede o tempo (`Stopwatch`), reconstrói o caminho e regista as
métricas pedidas no enunciado:

| Métrica | Definição |
|---|---|
| Nós explorados | nós retirados da fronteira e expandidos |
| Nós gerados | nós inseridos na fronteira |
| Iterações | voltas ao ciclo principal, incluindo entradas obsoletas retiradas do heap |
| Fronteira máxima | tamanho máximo da fila ou pilha, como aproximação da memória |
| Comprimento do caminho | células do caminho encontrado |

A ordem de expansão é guardada para a animação, mas desligada nas experiências para não afetar o tempo.

### 5.2 BFS

Explora por camadas de distância com uma fila FIFO. Cada célula é marcada como visitada quando entra na fila, por
isso entra uma única vez. É **completo e ótimo** com custos uniformes e corre em O(V + E), que numa grelha é O(n).

### 5.3 DFS

Segue um corredor até ao fim antes de recuar, com uma pilha. **Não é ótimo** quando há ciclos. Está incluído como
termo de comparação: equivale a um jogador que explora "às cegas", sem saber onde fica a saída. Em labirintos perfeitos
encontra o único caminho, e muitas vezes explorando menos nós do que o BFS (secção 7.4).

### 5.4 Dijkstra

Expande por ordem crescente do custo acumulado g(n) (Dijkstra, 1959), com um heap binário. Usa remoção preguiçosa:
em vez de atualizar a prioridade de um nó, insere-o de novo e ignora a entrada antiga quando ela sai do heap.

O custo de cada passo vem de um método virtual (`StepCost`), preparado para terrenos com custos diferentes. Com custos
uniformes expande os mesmos nós que o BFS e só paga o O(log n) do heap, o que torna a comparação dos dois um bom
exemplo do custo da fila de prioridade.

### 5.5 A\*

Expande por ordem de f(n) = g(n) + h(n) (Hart, Nilsson & Raphael, 1968), com h = distância de Manhattan à saída:
- **Ótimo:** numa grelha 4-conexa com custo 1, esta heurística é **admissível e consistente**. O caminho encontrado é
  ótimo e cada nó é fechado uma só vez.
- **Desempates:** primeiro pelo menor h, o que favorece os nós mais perto da saída, e depois pela ordem de inserção.
- **Weighted A\*:** um peso na heurística permite usar esta variante (mais rápida, não ótima). Não foi usada nas
  experiências.

A distância de Manhattan ignora as paredes. Num labirinto a saída "parece perto" muitas vezes enquanto o corredor se
afasta dela, por isso a qualidade da heurística depende da estrutura do labirinto. A secção 7.4 mostra que o A\*
explora 29 % dos nós do BFS nos labirintos do Prim, mas 98 % nos do GA.

### 5.6 Agente para portas e chaves

Com portas, a célula deixa de ser estado suficiente: ter ou não ter uma chave muda as ações possíveis. O
`KeyDoorSolver` faz um BFS no espaço de estados (célula, chaves apanhadas):
- **Codificação:** as chaves são uma máscara de k bits, e o estado é `máscara·n + célula`. O espaço tem n·2^k estados.
- **Transições:** ao entrar numa célula com chave, o bit correspondente fica ativo; uma porta só pode ser atravessada
  com o bit da sua chave.

O resultado é o percurso mais curto que apanha as chaves necessárias, e pode repetir células (ir a um beco buscar uma
chave e voltar). O agente serve para validar os puzzles e para medir o **desvio** que as chaves impõem (secção 7.5).
Na prática explora cerca de 44 % do espaço de estados.

### 5.7 Agentes NPC: guardas (R10)

Cada guarda é controlado por uma máquina de estados finita (FSM):

```
Patrulha ──vê o jogador──► Perseguição ──chega ao último ponto onde o viu──► Busca ──8 passos──► Regresso ──chega à rota──► Patrulha
                                ▲                                              │                    │
                                └──────────────────── vê o jogador ────────────┴────────────────────┘
```

**Perceção.** Linha de visão ao longo de corredores retos, com alcance de 6 células. É bloqueada por paredes e portas
fechadas. Em vista de cima é uma aproximação simples de "ver ao fundo do corredor".

**Comportamento por estado:**

| Estado | Comportamento |
|---|---|
| Patrulha | percorre a rota em vaivém |
| Perseguição | A\* até à última posição conhecida do jogador, recalculado a cada passo porque o alvo se move |
| Busca | passeio aleatório que evita voltar para trás, durante 8 passos |
| Regresso | A\* até ao ponto da rota onde estava |

**Portas.** A navegação recebe um predicado de passagem. Os guardas não têm chaves: só atravessam portas que o
jogador já abriu, e não veem através de portas fechadas.

**Porquê uma FSM.** Com quatro estados, uma FSM é mais simples e transparente do que uma *behaviour tree*, e cada
transição pode ser testada isoladamente (`NpcTests`).

**Lógica e visualização separadas.** A lógica (`GuardAgent`) não depende do Unity. No jogo, um componente
(`GuardController`) só desenha o guarda e avança a lógica a um ritmo configurável (3 células/s por omissão). Nas
experiências, a mesma lógica corre numa simulação com um jogador-robô (secção 7.6).

## 6. Difficulty and Fitness Modeling

### 6.1 Métricas estruturais (R05)

Todas as métricas são calculadas em O(n), a partir de um BFS desde a entrada e de uma passagem pelas células. Por
isso podem ser avaliadas milhares de vezes dentro da função de fitness.

| Métrica | Definição | Relação com a dificuldade |
|---|---|---|
| Comprimento da solução | células do caminho mais curto; rácio = / nº de células | mais caminho, mais tempo e mais oportunidades de erro |
| Tortuosidade | passos da solução / distância de Manhattan | quanto o caminho se afasta da direção "óbvia" |
| Becos sem saída | células com uma só abertura, sem contar a entrada e a saída | armadilhas que obrigam a voltar atrás |
| Profundidade dos becos | comprimento do corredor desde o beco até à primeira interseção | um beco profundo custa mais a descobrir |
| Interseções e fator de ramificação | células com 3+ aberturas; média de (aberturas − 1) nas células que não são becos | número de escolhas por célula |
| Ciclos | número ciclomático: arestas − células + componentes | caminhos alternativos tornam o labirinto mais permissivo |
| Decisões no caminho | células da solução com 2 ou mais opções para avançar, sem contar voltar para trás | pontos onde o jogador se pode enganar |
| Viragens | mudanças de direção ao longo da solução | ligadas à carga de orientação |
| Diversidade | distância de Hamming entre paredes, normalizada, média sobre pares | variedade do gerador (secção 7.3) |

Esta tabela cobre os fatores que o enunciado indica para a dificuldade (secção 6):
- **Dimensão:** largura e altura.
- **Comprimento do caminho:** comprimento da solução.
- **Becos:** número e profundidade.
- **Interseções e ramos:** fator de ramificação.
- **Caminhos alternativos:** ciclos.
- **Complexidade espacial:** tortuosidade e viragens.
- **Decisões:** decisões no caminho.

### 6.2 Pontuação de dificuldade

As métricas são resumidas numa pontuação em [0, 1]. Cada termo é normalizado e limitado a [0, 1]:

```
dificuldade = 0,30 · min(1, células / 1600)
            + 0,25 · min(1, rácio da solução / 0,5)
            + 0,20 · min(1, densidade de decisões / 0,4)
            + 0,15 · min(1, rácio de becos / 0,3)
            + 0,10 · (1 − min(1, rácio de ciclos / 0,1))
```

**Pesos:**
- A dimensão tem o maior peso porque é o fator com efeito mais direto no tempo de jogo (40×40 = 1).
- O comprimento da solução e as decisões vêm a seguir: são os pontos onde se gasta tempo e onde se erra.
- Os becos são armadilhas, mas um beco curto custa pouco.
- Os ciclos facilitam, porque oferecem caminhos alternativos.

As constantes de normalização correspondem, aproximadamente, aos valores máximos observados nas experiências. Por
exemplo, o rácio da solução raramente passa 0,5.

**Limitações:**
- Os pesos foram definidos à mão.
- A pontuação ignora as portas e os guardas.
- Na secção 7.3 a pontuação classifica o Backtracker como o gerador mais fácil, contra a intuição de que os seus
  corredores longos e becos profundos são difíceis para um humano.

O estudo piloto do capítulo 8 dá uma primeira indicação, com só 2 participantes: a dificuldade percebida acompanhou
os níveis, mas entre os geradores seguiu o comprimento da solução e não a pontuação, e os becos quase não contaram.
Calibrar os pesos exige mais participantes.

### 6.3 Funções de fitness (R07)

Foram desenhadas quatro funções de fitness, todas com valores em [0, 1] e 0 para um labirinto sem solução. Essa
situação não chega a acontecer, por causa da representação, mas a verificação fica por segurança.

| Fitness | Definição | Intenção |
|---|---|---|
| F1 *SolutionLength* | rácio da solução | o objetivo mais simples: solução longa |
| F2 *Complexity* | 0,4 · solução/0,5 + 0,3 · becos/0,3 + 0,3 · decisões/0,4 | solução longa **e** muitas armadilhas e escolhas |
| F3 *Engagement* | 0,35 · decisões/0,4 + 0,25 · profundidade dos becos/6 + 0,25 · viragens/0,7 + 0,15 · solução/0,4 | navegação "interessante": escolhas frequentes, becos fundos que obrigam a voltar, poucas retas longas, comprimento razoável |
| F4 *TargetDifficulty* | 1 − erro ponderado entre as métricas e os alvos de um perfil (pesos 0,35 / 0,25 / 0,25 / 0,15 para solução, becos, decisões, ciclos) | gerar um nível com características pedidas (secção 6.4) |

Cada termo é limitado a [0, 1] antes da soma ponderada.

**Comportamento esperado e observado (secção 7.3):**
- **F1** produz "serpentes": soluções muito longas, que em 10×10 percorrem 68 % das células.
- **F2** satura em 10×10 (fitness ≈ 1,0 e paragem antecipada por volta da geração 50). Quando todos os termos atingem
  o limite, a fitness deixa de distinguir os indivíduos.
- **F3** gera os becos mais profundos em 10×10, mas em 30×30 não supera o Backtracker. Partindo de árvores de
  Kruskal, a pesquisa não chega a estruturas de corredores longos com 80 gerações.
- **Ciclos:** nenhuma das três primeiras funções os recompensa, e o GA quase não os cria. O limiar de ciclos só é útil
  com F4 nos perfis Fácil e Médio, que pedem ciclos.

A comparação mostra que a forma da fitness determina o tipo de labirinto. Objetivos simples (F1) são fáceis de
otimizar mas pouco interessantes. Objetivos compostos (F2, F3) precisam de normalizações bem escolhidas para não
saturar cedo.

### 6.4 Níveis de dificuldade

Cada nível é um perfil (`DifficultyProfile`):

| Nível | Dimensão | *Braid* | Saída | Portas | Guardas | Alvos (solução / becos / decisões / ciclos) | Pontuação |
|---|---|---|---|---|---|---|---|
| Fácil | 10×10 | 0,6 | cantos opostos | 0 | 0 | 0,20 / 0,05 / 0,15 / 0,08 | 0–0,38 |
| Médio | 20×20 | 0,25 | cantos opostos | 1 | 1 | 0,20 / 0,15 / 0,25 / 0,03 | 0,38–0,55 |
| Difícil | 30×30 | 0 | mais distante | 2 | 2 | 0,30 / 0,25 / 0,35 / 0 | 0,55–0,72 |
| Expert | 40×40 | 0 | diâmetro | 3 | 3 | 0,40 / 0,30 / 0,40 / 0 | 0,72–1 |

A geração depende da família:
- **Construtivos:** *generate-and-test*. O sistema gera, faz *braiding*, coloca a entrada e a saída e calcula a
  pontuação. Repete até 10 vezes (seeds `s + a·7919`) até cair no intervalo do nível; se nenhuma tentativa cair,
  fica a mais próxima.
- **GA:** a fitness F4 com os alvos do perfil guia a pesquisa diretamente, com até 2 tentativas por causa do custo.

Em ambos os casos as portas e os guardas são colocados depois. Os limites dos intervalos (0,38, 0,55, 0,72) foram
ajustados à distribuição das pontuações observada nas experiências, para cada nível ser atingível com os construtivos.

### 6.5 Dificuldade adaptativa (R11)

A dificuldade adaptativa mantém o desafio próximo da competência do jogador, a ideia do estado de *flow*
(Csikszentmihalyi, 1990) e do ajuste dinâmico de dificuldade (Hunicke, 2005).

**Nível contínuo.** Em vez de saltar entre os quatro níveis, usa-se t ∈ [0, 1] (0 = Fácil, 1 = Expert). Começa em
0,25. O perfil é interpolado entre os dois níveis vizinhos:
- **Dimensão, *braid*, alvos e intervalo:** interpolação linear.
- **Portas e guardas:** arredondados.
- **Colocação da saída:** muda a meio do intervalo.

**Medidas de desempenho** em cada tentativa:
- **Eficiência:** passos ótimos / passos dados, sendo 0 se o jogador não chegar à saída.
- **Ritmo:** segundos por passo ótimo.

**Regra de atualização** (passo de 0,12):

| Resultado da tentativa | Variação do nível |
|---|---|
| Não chegou à saída (desistiu, foi apanhado ou esgotou o tempo) | −0,12 |
| Eficiência < 0,4 ou ≥ 1,2 s por passo | −0,12 |
| Eficiência ≥ 0,7 e ≤ 0,45 s por passo | +0,12 |
| Eficiência ≥ 0,7, mas mais lento | +0,06 |
| Restantes casos | 0 |

A regra é deliberadamente simples e assimétrica: falhar baixa o nível mais depressa do que um sucesso mediano o sobe,
para evitar frustração. São precisos 9 sucessos claros seguidos para ir de 0 a 1 (7 a partir do nível inicial).

**Limitações:** os limiares (0,4, 0,7, 0,45 s e 1,2 s) foram definidos à mão. O bloco C dos testes com jogadores
(capítulo 8) avalia se o ajuste corresponde à perceção dos jogadores. No estudo piloto só um participante o jogou, e
em 3 labirintos o nível quase não se afastou do ponto de partida.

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
e becos profundos, pode ser *mais* difícil para um humano. O estudo piloto (secção 8.4) aponta nesse sentido: os
2 participantes acharam o Backtracker mais difícil do que o Prim e a Recursive Division. A secção 9.5 discute este
ponto.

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
- Os pesos da pontuação de dificuldade e das funções de fitness foram definidos à mão e não foram calibrados com
  dados de jogadores.

## 8. Gameplay and User Evaluation

Este capítulo apresenta um **estudo piloto com 2 participantes**. O protocolo prevê 4 a 12, por isso os resultados
servem para verificar o protocolo e a ferramenta e para dar primeiras indicações, mas **não permitem generalizar**.
Todos os números são descritivos.

### 8.1 Objetivos

Os testes verificam se as medidas estruturais e o modelo de dificuldade correspondem à experiência real de navegação.
As questões são quatro:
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
- **Execução:** a aplicação conduz a sessão (`Playtesting/`, `UI/MazeApp.Playtest.cs`), aplica o limite de tempo,
  mostra os questionários e esconde os nomes dos geradores e as métricas. Grava três ficheiros em
  `Experiments/playtests/`: tentativas, respostas por labirinto e questionário final.
- **Análise:** descritiva (médias ± desvio-padrão, correlações de Spearman), feita com
  `Experiments/analyze_playtests.py`. O labirinto de treino fica de fora.

As sessões de ensaio feitas pelos autores para testar a ferramenta foram apagadas e não entram nos dados.

### 8.3 Participantes

Participaram 2 pessoas (P01 e P02), no dia 3 de dezembro de 2026. Ambas jogam videojogos com pouca frequência
(2 em 5) e têm pouca experiência com labirintos ou *puzzles* (3 e 2 em 5).

| Participante | Blocos jogados | Labirintos analisados | Ordem no bloco A | Ordem no bloco B |
|---|---|---|---|---|
| P01 | treino, A, B | 7 | Backtracker, Prim, GA, Rec. Division | Fácil, Médio, Difícil |
| P02 | treino, A, B, C | 10 | Prim, Rec. Division, Backtracker, GA | Médio, Difícil, Fácil |

O P01 fez a sessão sem o bloco C, por isso só há dados da dificuldade adaptativa do P02. No total foram analisadas
17 tentativas. Nenhum participante deixou comentários escritos.

### 8.4 Resultados

**Resumo por condição** (média dos 2 participantes; o bloco C tem 3 tentativas de um só participante):

| Condição | Pontuação de dificuldade | Saída encontrada | Tempo (s) | Dificuldade percebida | Gosto | Perdido | Repetir |
|---|---|---|---|---|---|---|---|
| A: Prim | 0,58 | 2/2 | 25 | 2,0 | 2,5 | 1,5 | 2,5 |
| A: Rec. Division | 0,60 | 2/2 | 32 | 2,5 | 3,5 | 2,0 | 2,0 |
| A: Backtracker | 0,47 | 2/2 | 59 | 3,0 | 3,5 | 3,0 | 4,5 |
| A: GA (Engagement) | 0,67 | 2/2 | 88 | 3,5 | 3,5 | 3,5 | 3,0 |
| B: Fácil | 0,36 | 2/2 | 8 | 1,0 | 1,0 | 1,0 | 1,0 |
| B: Médio | 0,45 | 2/2 | 35 | 3,0 | 3,5 | 1,5 | 3,5 |
| B: Difícil | 0,69 | 0/2 | – | 5,0 | 4,5 | 4,5 | 4,0 |
| C: Adaptativo | 0,42 | 2/3 | 29 | 2,3 | 3,0 | 1,7 | 3,0 |

O tempo é a média só das tentativas concluídas. As tabelas completas e os gráficos estão em
`Experiments/playtests/analysis/`.

*Figuras a acrescentar: `pt_blocks.png` (dificuldade percebida, gosto e tempo por condição) e
`pt_perceived_vs_score.png`.*

**Q1: os níveis e a pontuação de dificuldade.**
- **Os dois participantes ordenaram os três níveis como o modelo prevê:** Fácil < Médio < Difícil, em sentido estrito.
  O Fácil teve 1 em 5 nos dois casos e o Difícil 5 em 5 nos dois.
- **O nível Difícil não foi concluído por nenhum dos dois.** O P01 foi apanhado por um guarda aos 163 s e o P02
  esgotou os 5 minutos. Com 30×30, 2 portas e 2 guardas, o percurso com chaves tem cerca de 280 passos, e os dois
  participantes recuaram 13 a 14 vezes. O nível Difícil parece demasiado exigente para jogadores pouco experientes.
- Juntando todas as tentativas, a dificuldade percebida acompanha a pontuação de dificuldade (ρ = +0,67, n = 17).
  No entanto, acompanha ainda mais o comprimento da solução (ρ = +0,76) e sobretudo o tempo gasto (ρ = +0,90).

**Q2: os geradores.**
- Os jogadores ordenaram os geradores por dificuldade como **GA (3,5) > Backtracker (3,0) > Recursive Division
  (2,5) > Prim (2,0)**. É exatamente a ordem do comprimento médio da solução (149, 142, 65 e 42 células) e do tempo
  gasto.
- **A pontuação de dificuldade ordena-os de outra forma.** Coloca o Backtracker como o mais fácil (0,47) e o Prim e a
  Recursive Division acima dele (0,58 e 0,60). Para estes dois jogadores, a intuição discutida na secção 7.3
  confirma-se: o Backtracker é mais difícil do que a pontuação diz, e o Prim mais fácil.
- **Os becos quase não enganaram os jogadores.** Em 17 tentativas houve só 8 entradas em becos, em labirintos com
  1 599 becos no total. No Prim, com 138 becos por labirinto, nenhum dos dois entrou num único beco. Com a vista de
  cima os becos veem-se de longe e evitam-se, por isso a parte da pontuação que premeia os becos (15 %) não se traduz
  em dificuldade.
- **Gosto:** o labirinto preferido foi o do GA para o P01 e o do Backtracker para o P02, os dois geradores com
  soluções mais longas. O Prim teve o gosto mais baixo do bloco (2,5) e o Backtracker a maior vontade de repetir (4,5).

**Q3: medidas objetivas e perceção.**
- A eficiência no bloco A foi muito alta (0,87 a 1,0): com o labirinto todo visível, os jogadores seguem quase o
  caminho ótimo nos labirintos sem portas.
- Sentir-se perdido acompanha os recuos (ρ = +0,50), mas não as entradas em becos (ρ = +0,14), que quase não
  aconteceram.
- O gosto aumentou com a dificuldade percebida (ρ = +0,83): os labirintos mais fáceis foram os menos apreciados, e o
  nível Fácil teve 1 em 5 de gosto nos dois casos. A frustração também aumentou com a dificuldade (ρ = +0,65), mas
  menos.

**Q4: portas, guardas e dificuldade adaptativa.**
- No questionário final, as portas e chaves tiveram 4 em 5 (respostas 5 e 3) e os guardas 4,5 (respostas 5 e 4).
  Os dois deram 5 à experiência no geral.
- **Dificuldade adaptativa (só o P02):** o nível passou de 0,25 para 0,31, depois de um labirinto concluído com
  eficiência 0,78 mas devagar (+0,06). Voltou a descer para 0,19 quando o jogador foi apanhado por um guarda (−0,12).
  Os três labirintos ficaram entre o Fácil e o Médio. O P02 deu 3 em 5 à pergunta "a dificuldade ajustou-se bem".
  Com 3 labirintos e passos de 0,06–0,12, o nível quase não se afasta do ponto de partida. São precisos mais
  labirintos ou um passo maior para o ajuste se notar. (*Figura a acrescentar: `pt_adaptive.png`.*)

### 8.5 Limitações

- **Só 2 participantes.** É um estudo piloto. As médias, as ordenações e as correlações podem mudar com mais pessoas.
  As correlações juntam 17 tentativas de 2 pessoas, que não são independentes. Não foram feitos testes estatísticos.
- **Contrabalançamento incompleto.** No bloco A só foram usadas 2 das 4 ordens previstas e no bloco B 2 das 6, por
  isso os efeitos de ordem não estão equilibrados.
- **Dados da dificuldade adaptativa de um só participante.** Não chegam para avaliar a regra.
- **Dois participantes com perfil semelhante** (pouca experiência em jogos), o que não representa jogadores mais
  experientes.
- **Limitações do próprio desenho** (secção 9 do protocolo):
  - A vista de cima mostra o labirinto inteiro.
  - A ordem dos blocos é fixa.
  - O bloco B varia vários fatores ao mesmo tempo.
  - Cada conceito é medido com uma só pergunta.
  - O investigador está presente durante o jogo.

## 9. Discussion

### 9.1 Construtivo ou baseado em pesquisa?

Os resultados mostram um compromisso claro entre **velocidade e variedade** de um lado e **controlo** do outro.

Os construtivos geram um labirinto 30×30 em menos de 0,2 ms e, entre eles, cobrem regiões muito diferentes do espaço
de labirintos: o Backtracker produz corredores longos e poucos becos, o Prim e o Kruskal muitos becos curtos e
caminhos quase retos, a Recursive Division uma estrutura em caixas com estrangulamentos (secção 7.3). A desvantagem é
que o designer só escolhe o algoritmo: não pode pedir, por exemplo, "uma solução longa **e** muitos becos", porque
nenhum construtivo produz essa combinação.

O GA consegue precisamente isso. Com as funções *SolutionLength* e *Complexity* atinge regiões do *expressive range*
que nenhum construtivo alcança, e a variância das métricas é muito menor, ou seja, o resultado é previsível. O preço é
duplo: cerca de 4 ordens de grandeza a mais de tempo (~1,3 s em 30×30) e menos variedade dentro de cada objetivo. Na
prática, o GA serve para gerar níveis antes do jogo ou num ecrã de carregamento; durante o jogo, um construtivo com
*generate-and-test* (secção 6.4) é a escolha razoável.

### 9.2 O que a representação e a fitness ensinam

Dois resultados sobre o GA merecem destaque:

- **A representação impõe um viés.** A representação indireta garante labirintos válidos sem reparação, mas como a
  população inicial são labirintos de Kruskal, o GA herda essa textura. Com a fitness *Engagement*, que premeia becos
  profundos, o GA não chega em 30×30 às estruturas de corredores longos que o Backtracker produz de imediato. Garantir
  a validade por construção restringiu, na prática, a parte do espaço que a pesquisa explora a partir do ponto de
  partida, um efeito descrito na literatura de *search-based PCG* (secção 2.5).
- **A forma da fitness importa tanto como o objetivo.** Objetivos simples (*SolutionLength*) otimizam-se facilmente
  mas produzem labirintos pouco interessantes ("serpentes"). Objetivos compostos precisam de normalizações bem
  escolhidas: em 10×10 a *Complexity* satura em ~1,0 a meio da pesquisa, e a partir daí deixa de distinguir os
  indivíduos. Em 20×20 e 30×30 nenhuma variante convergiu em 80 gerações, por isso as conclusões sobre o GA nessas
  dimensões dependem do orçamento escolhido.

### 9.3 Estrutura, heurísticas e solvers

A comparação dos solvers confirma a teoria e acrescenta uma observação útil para jogos. BFS e Dijkstra expandem os
mesmos nós; o Dijkstra só paga o custo do heap. O A\* é ótimo, mas a sua vantagem depende do labirinto: explora 29 %
dos nós do BFS nos labirintos do Prim e 98 % nos do GA (secção 7.4). A heurística de Manhattan é informativa quando o
caminho real se parece com a linha reta (tortuosidade baixa) e enganadora quando o labirinto foi otimizado para
caminhos longos e sinuosos. Em geral, os labirintos que são "difíceis" pelas métricas estruturais são também os que
tornam inútil a heurística mais simples, o que sugere que o desempenho do A\* pode servir, ele próprio, como métrica de
dificuldade.

### 9.4 Mecânicas e gerador interagem

As secções 7.5 e 7.6 mostram que o efeito das portas e dos guardas depende muito do gerador:

- As **chaves** mais do que duplicam o percurso nos construtivos, mas acrescentam só 15–21 % nos labirintos do GA,
  porque aí a solução já percorre um terço do labirinto e não há onde esconder uma chave longe dela.
- Os **mesmos dois guardas** apanham um jogador que os ignora em 83–93 % dos labirintos do GA e em 17–27 % dos
  construtivos (30×30).

A consequência para o design é que **a dificuldade não pode ser calculada só a partir da estrutura** nem com um
número fixo de portas ou guardas por nível. Um nível "Difícil" com 2 guardas é muito mais difícil se o labirinto vier
do GA. A pontuação de dificuldade devia incluir o desvio imposto pelas chaves e a exposição às patrulhas, e o número
de guardas devia depender do comprimento da solução.

### 9.5 Modelo de dificuldade e experiência dos jogadores

A pontuação de dificuldade (secção 6.2) classifica o GA como o mais difícil e o Backtracker como o mais fácil, porque
premeia decisões e becos. A intuição diz que os corredores longos e os becos profundos do Backtracker podem ser
difíceis para um humano, e a vista de cima, que mostra o labirinto inteiro, favorece o planeamento e pode tornar os
labirintos de muitas escolhas mais fáceis do que as métricas sugerem.

O estudo piloto (capítulo 8), com só 2 participantes, dá as primeiras indicações:

- **Os níveis funcionam.** Os dois participantes ordenaram Fácil < Médio < Difícil exatamente como o modelo prevê.
  O nível Difícil, porém, não foi concluído por nenhum deles, o que sugere que está demasiado exigente para jogadores
  pouco experientes.
- **Entre os geradores, a perceção seguiu o comprimento da solução e não a pontuação.** A ordem percebida foi
  GA > Backtracker > Recursive Division > Prim, igual à do comprimento da solução e do tempo gasto. A pontuação põe o
  Backtracker em último. A intuição da secção 7.3 confirma-se para estes dois jogadores.
- **Os becos quase não pesaram.** Com a vista de cima os jogadores viram os becos e evitaram-nos: houve 8 entradas em
  becos em 17 tentativas. A parte da pontuação que premeia os becos e as decisões (35 %) mede armadilhas que, nesta
  vista, quase não armadilham. Na primeira pessoa o resultado seria provavelmente outro.

Se estas indicações se confirmarem com mais participantes, a fórmula devia dar mais peso ao comprimento da solução e
menos aos becos, ou ser calibrada separadamente para cada tipo de vista. Com 2 participantes isto é uma hipótese, não
uma conclusão. Por isso, as afirmações deste relatório sobre "dificuldade" continuam a referir-se sobretudo à
dificuldade *estrutural* medida pela pontuação.

### 9.6 Limitações

- **Labirintos perfeitos.** A maioria das experiências usou labirintos sem ciclos, por isso o DFS foi sempre ótimo e
  o efeito do *braiding* nos solvers ficou por medir.
- **Orçamento do GA.** Com 40 indivíduos e 80 gerações o GA não convergiu em 20×20 e 30×30, e os parâmetros não foram
  afinados com um estudo de sensibilidade.
- **Pesos definidos à mão.** A pontuação de dificuldade, as funções de fitness e a dificuldade adaptativa usam pesos e
  limiares escolhidos pelos autores, ainda não calibrados com dados de jogadores.
- **Simulação dos guardas.** O jogador-robô não reage ao perigo, por isso mede a exposição do caminho e não o risco
  para um jogador real.
- **Métrica de diversidade.** A distância de Hamming entre paredes não distingue os geradores (≈ 0,5 para todos);
  a diversidade foi avaliada sobretudo no espaço das métricas.
- **Avaliação com jogadores muito limitada.** É a limitação principal. O estudo piloto teve 2 participantes com perfil
  semelhante, o contrabalançamento ficou incompleto e a dificuldade adaptativa só foi jogada por um deles. Os
  resultados do capítulo 8 são indicações, não conclusões.

## 10. Conclusion and Future Work

### 10.1 Conclusões

Foi desenvolvido em Unity/C# um sistema completo de geração, resolução e avaliação de labirintos, que cumpre os
requisitos obrigatórios R01–R08 e as extensões R09–R11. A extensão avançada R12 foi cumprida com uma ferramenta de
testes integrada no jogo, um protocolo e um estudo piloto com 2 participantes.

As principais conclusões da avaliação experimental são:

1. **Os geradores construtivos são rápidos e variados, mas cada um tem um viés forte e fixo.** O algoritmo escolhido
   determina o tipo de labirinto: corredores longos (Backtracker), muitas escolhas curtas (Prim, Kruskal) ou
   estrutura em caixas (Recursive Division).
2. **O GA dá controlo sobre as propriedades do labirinto**, alcançando combinações que nenhum construtivo produz, a
   um custo de tempo muito maior e com menos variedade. A representação indireta garante a validade, mas herda o viés
   do Kruskal.
3. **O desempenho do A\* depende da estrutura do labirinto**: quanto mais tortuoso o caminho, menos útil é a
   heurística de Manhattan.
4. **As mecânicas de jogo interagem com o gerador**: as chaves pouco acrescentam nos labirintos do GA e os guardas
   são muito mais perigosos neles. A dificuldade deve, por isso, ser avaliada sobre o conteúdo completo e não só sobre
   a estrutura.
5. **O estudo piloto sugere que o modelo de dificuldade acerta nos níveis, mas não entre geradores.** Os 2
   participantes ordenaram os níveis como previsto, mas entre os geradores seguiram o comprimento da solução e não a
   pontuação. Com a vista de cima os becos quase não contaram. A confirmar com mais participantes.

### 10.2 Trabalho futuro

- **Alargar os testes com jogadores** a pelo menos 12 participantes, para completar o contrabalançamento, e usar os
  dados para **calibrar o modelo de dificuldade**: por exemplo, ajustar os pesos da pontuação por regressão sobre a
  dificuldade percebida e incluir nela as portas e os guardas. Rever também o nível Difícil e o passo da dificuldade
  adaptativa, que no estudo piloto se mostraram demasiado exigente e demasiado lento, respetivamente.
- **Explorar outros métodos de pesquisa**: *simulated annealing* e, sobretudo, algoritmos de qualidade-diversidade como
  o MAP-Elites (Mouret & Clune, 2015), que procuram labirintos bons **e** diferentes, respondendo diretamente à falta
  de variedade do GA.
- **Estudar a sensibilidade do GA** à população, ao número de gerações e à mutação, e experimentar outras
  representações (por exemplo, pesos aplicados a um Recursive Backtracker) para evitar o viés do Kruskal.
- **Repetir as experiências com *braiding***, para comparar os solvers em labirintos com caminhos alternativos.
- **Um jogador simulado mais realista** para os guardas, que evite as patrulhas (A\* com custo extra perto dos
  guardas), e guardas cujo número dependa do comprimento da solução.
- **Uniformidade e escala**: acrescentar o algoritmo de Wilson para comparar com um gerador sem viés, e usar o
  algoritmo de pontes de Tarjan na colocação das portas para labirintos grandes.
- **Experiência de jogo**: vista na primeira pessoa (como no tutorial da Catlike Coding), minimapa e regeneração do
  labirinto durante o jogo, e repetir os testes com jogadores nessa configuração.

## Referências

*Confirmar os dados de cada referência antes da entrega.*

- Buck, J. (2011). *Maze Generation: Algorithm Recap*. https://weblog.jamisbuck.org/2011/2/7/maze-generation-algorithm-recap.html
- Buck, J. (2015). *Mazes for Programmers: Code Your Own Twisty Little Passages*. Pragmatic Bookshelf.
- Catlike Coding. *Maze* (tutorial de Unity). https://catlikecoding.com/unity/tutorials/maze/
- Csikszentmihalyi, M. (1990). *Flow: The Psychology of Optimal Experience*. Harper & Row.
- Dijkstra, E. W. (1959). A note on two problems in connexion with graphs. *Numerische Mathematik*, 1, 269–271.
- Dormans, J. (2010). Adventures in level design: Generating missions and spaces for action adventure games.
  *Proceedings of the 2010 Workshop on Procedural Content Generation in Games (PCGames)*. ACM.
- Dormans, J., & Bakkes, S. (2011). Generating missions and spaces for adaptable play experiences. *IEEE Transactions
  on Computational Intelligence and AI in Games*, 3(3), 216–228.
- Goldberg, D. E. (1989). *Genetic Algorithms in Search, Optimization, and Machine Learning*. Addison-Wesley.
- Hart, P. E., Nilsson, N. J., & Raphael, B. (1968). A formal basis for the heuristic determination of minimum cost
  paths. *IEEE Transactions on Systems Science and Cybernetics*, 4(2), 100–107.
- Hunicke, R. (2005). The case for dynamic difficulty adjustment in games. *Proceedings of the 2005 ACM SIGCHI
  International Conference on Advances in Computer Entertainment Technology (ACE)*, 429–433.
- Kruskal, J. B. (1956). On the shortest spanning subtree of a graph and the traveling salesman problem.
  *Proceedings of the American Mathematical Society*, 7(1), 48–50.
- Millington, I., & Funge, J. (2009). *Artificial Intelligence for Games* (2.ª ed.). Morgan Kaufmann.
- Mouret, J.-B., & Clune, J. (2015). Illuminating search spaces by mapping elites. *arXiv:1504.04909*.
- Prim, R. C. (1957). Shortest connection networks and some generalizations. *Bell System Technical Journal*, 36(6),
  1389–1401.
- Russell, S., & Norvig, P. (2020). *Artificial Intelligence: A Modern Approach* (4.ª ed.). Pearson.
- Shaker, N., Togelius, J., & Nelson, M. J. (2016). *Procedural Content Generation in Games*. Springer.
- Smith, G., & Whitehead, J. (2010). Analyzing the expressive range of a level generator. *Proceedings of the 2010
  Workshop on Procedural Content Generation in Games (PCGames)*. ACM.
- Tarjan, R. E. (1974). A note on finding the bridges of a graph. *Information Processing Letters*, 2(6), 160–161.
- Togelius, J., Yannakakis, G. N., Stanley, K. O., & Browne, C. (2011). Search-based procedural content generation:
  A taxonomy and survey. *IEEE Transactions on Computational Intelligence and AI in Games*, 3(3), 172–186.
- Wilson, D. B. (1996). Generating random spanning trees more quickly than the cover time. *Proceedings of the 28th
  Annual ACM Symposium on Theory of Computing (STOC)*, 296–303.
- Yannakakis, G. N., & Togelius, J. (2011). Experience-driven procedural content generation. *IEEE Transactions on
  Affective Computing*, 2(3), 147–161.
- Yannakakis, G. N., & Togelius, J. (2018). *Artificial Intelligence and Games*. Springer.
