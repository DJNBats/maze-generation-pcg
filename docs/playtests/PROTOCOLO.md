# Protocolo dos testes com jogadores (R12)

Este documento descreve como são feitas as sessões de teste da secção 9 do enunciado: o que se quer saber, o desenho
experimental, o guião do investigador, o questionário e o plano de análise. A aplicação conduz a sessão sozinha
(**Play ▸ painel "Teste com jogadores (R12)"**); este protocolo garante que todas as sessões decorrem da mesma forma.

## 1. Questões de investigação

| ID | Pergunta | Dados usados |
|---|---|---|
| Q1 | O modelo de dificuldade (secção 6) corresponde ao que os jogadores sentem? A dificuldade percebida sobe de Fácil para Médio e para Difícil, e acompanha a pontuação de dificuldade? | bloco B; `q_difficulty` × `difficulty_score` |
| Q2 | Os jogadores notam diferenças entre os labirintos dos vários geradores (dificuldade, gosto, sentir-se perdido)? Qual preferem? | bloco A; questionário final |
| Q3 | As medidas objetivas de navegação (tempo, movimentos, entradas em becos, recuos) acompanham a perceção dos jogadores? | todos os blocos |
| Q4 | As portas e chaves (R09) e os guardas (R10) tornam o jogo mais interessante? A dificuldade adaptativa (R11) ajusta-se ao jogador? | blocos B e C; questionário final |

## 2. Desenho experimental

Desenho **intra-sujeitos**: todos os participantes jogam todas as condições, o que compensa o número reduzido de
participantes. Cada sessão tem até 11 labirintos:

| Bloco | Labirintos | Configuração | Objetivo |
|---|---|---|---|
| Treino | 1 | Kruskal 10×10, 1 porta, 1 guarda | aprender os controlos, as chaves e os guardas (não entra na análise) |
| A — geradores | 4 | Backtracker, Prim, Recursive Division, GA (*Engagement*); 20×20, sem portas nem guardas, entrada e saída em cantos opostos | comparar só a estrutura dos labirintos (Q2) |
| B — níveis | 3 | perfis Fácil (10×10), Médio (20×20, 1 porta, 1 guarda) e Difícil (30×30, 2 portas, 2 guardas), gerados com Kruskal | validar o modelo de dificuldade (Q1) |
| C — adaptativo | 3 | o perfil de cada labirinto é ajustado pelo desempenho no anterior (começa no nível 0,25) | avaliar a dificuldade adaptativa (Q4) |

Regras comuns a todos os labirintos:
- **Uma tentativa por labirinto.** A tentativa termina ao chegar à saída, ao desistir, ao ser apanhado por um guarda ou
  ao fim de **5 minutos** (contados a partir do primeiro movimento).
- Depois de cada labirinto há um **questionário curto** (5 perguntas). No fim há o **questionário final**.
- Durante a sessão o painel **não mostra** o nome do gerador nem as métricas, para não influenciar as respostas.

**Contrabalançamento.** A ordem das condições dentro dos blocos A e B é dada por quadrados latinos de Williams,
escolhidos pelo número do participante (P01, P02, …):
- No bloco A, cada gerador aparece uma vez em cada posição a cada 4 participantes. Cada par "gerador X logo antes do
  gerador Y" também aparece uma vez.
- No bloco B, o mesmo acontece a cada 6 participantes.

Assim, a aprendizagem e o cansaço não favorecem sempre a mesma condição. A ordem dos blocos é fixa (treino → A → B → C),
para as mecânicas serem introduzidas aos poucos.

**Seeds.** Dependem do participante. Cada condição é vista em labirintos diferentes, o que permite tirar conclusões
sobre o gerador e não sobre um labirinto concreto. A mesma ID dá sempre a mesma sessão (reprodutível).

**Número de participantes.** O mínimo é 4, um ciclo completo do bloco A. O recomendado é **12**, que completa o
contrabalançamento dos dois blocos (múltiplo de 4 e de 6). Cada sessão demora cerca de 20 a 30 minutos.

## 3. Participantes e ética

- Participação voluntária, de pessoas maiores de idade, recrutadas por conveniência (colegas, amigos, família).
- Os ficheiros não guardam nomes, só o código do participante (P01, P02, …). Não se faz nenhuma ligação entre nomes
  e códigos.
- O participante pode parar a qualquer momento sem dar explicações.
- Os dados servem só para este trabalho.

Texto de consentimento, para ler ao participante antes de começar:

> Este teste faz parte de um trabalho da disciplina de Inteligência Artificial para Jogos. Vais jogar cerca de dez
> labirintos curtos e responder a umas perguntas rápidas depois de cada um. Demora 20 a 30 minutos. Estamos a avaliar
> os labirintos, não a ti. O jogo regista o tempo e os movimentos e guarda as tuas respostas com um código, sem o teu
> nome. Podes parar quando quiseres. Aceitas participar?

## 4. Material

- Computador com o projeto aberto no Unity 6.6 (cena `MazeScene`) ou com uma *build* do jogo, teclado e rato.
- Um local calmo e sempre o mesmo ecrã, se possível.
- Uma *build* (File ▸ Build Profiles ▸ Windows ▸ Build) permite fazer sessões noutros computadores. Nesse caso os
  ficheiros ficam na pasta de dados da aplicação: o botão **"Abrir pasta dos registos"** no ecrã final abre-a.
  Os ficheiros de todos os computadores devem depois ser juntos em `Experiments/playtests/`.

## 5. Procedimento do investigador

**Antes de cada sessão**
1. Abrir a cena `MazeScene` e carregar em **Play**.
2. No painel **"Teste com jogadores (R12)"**, confirmar o código sugerido (o próximo livre, por exemplo P04) e que os
   quatro blocos estão ativos.

**Durante a sessão**
3. Ler o texto de consentimento (secção 3). Se o participante não aceitar, não se faz a sessão.
4. Explicar o jogo com o guião abaixo e carregar em **"Iniciar sessão"**.
5. Deixar o participante jogar sozinho. **Não dar dicas** sobre o caminho e não dizer qual é o gerador. Só se
   respondem dúvidas sobre os controlos e o questionário.
6. Se for preciso parar, usar **"Terminar a sessão mais cedo"**: o labirinto em curso não conta e segue-se o
   questionário final.
7. No fim, o participante preenche o questionário final e carrega em **"Concluir"**.

**Depois da sessão**
8. Carregar em **"Voltar ao painel principal"**: o código seguinte é proposto automaticamente.
9. No fim do dia, fazer commit dos ficheiros de `Experiments/playtests/`.

Guião para ler ao participante:

> Vais ver um labirinto visto de cima. Controlas a esfera roxa com as setas ou com WASD. Tens de ir da entrada
> (quadrado verde) até à saída (quadrado vermelho). O tempo só começa no primeiro movimento. Nalguns labirintos há
> portas coloridas: cada chave abre a porta da mesma cor. Também pode haver guardas que patrulham e te perseguem quando
> te veem; se te apanharem, esse labirinto termina. Cada labirinto tem um máximo de 5 minutos e podes desistir.
> Depois de cada labirinto respondes a cinco perguntas rápidas. O primeiro labirinto é só para treinar.

## 6. Dados registados

Todos os ficheiros estão em `Experiments/playtests/`, em formato CSV (UTF-8).

| Ficheiro | Uma linha por | Conteúdo principal |
|---|---|---|
| `playtests.csv` | tentativa | `run_id`, participante, bloco, condição, gerador, seed, métricas do labirinto (`difficulty_score`, `solution_length`, `dead_ends`, `decisions_on_path`), resultado (`completed`, `timed_out`, `caught`), `time_s`, `moves`, `optimal_steps`, `efficiency`, `dead_end_entries`, `backtracks`, chaves, portas trancadas, `times_spotted` |
| `questionnaire.csv` | labirinto respondido | `run_id` (liga à tentativa), participante, bloco, condição, as 5 respostas e o comentário |
| `participants.csv` | participante | respostas do questionário final, labirinto preferido do bloco A e comentário |

As tentativas de jogo livre (fora de uma sessão) também vão para `playtests.csv`, mas sem participante, e não entram
na análise.

## 7. Questionário

Todas as perguntas usam uma escala de Likert de 1 a 5.

**Depois de cada labirinto**

| Variável | Pergunta | 1 | 5 |
|---|---|---|---|
| `q_difficulty` | Quão difícil foi este labirinto? | muito fácil | muito difícil |
| `q_enjoyment` | Quanto gostaste de jogar este labirinto? | nada | muito |
| `q_lost` | Quão perdido(a) te sentiste? | nada | completamente |
| `q_frustration` | Quão frustrante foi? | nada | muito |
| `q_replay` | Gostavas de jogar outro labirinto como este? | de todo | sem dúvida |

Também há um comentário opcional.

**No fim da sessão**

| Variável | Pergunta (1 = discordo totalmente, 5 = concordo totalmente, salvo indicação) |
|---|---|
| `q_games_experience` | Com que frequência jogas videojogos? (1 = nunca, 5 = todos os dias) |
| `q_puzzle_experience` | Que experiência tens com labirintos ou jogos de puzzle? (1 = nenhuma, 5 = muita) |
| `q_doors_keys` | As portas e chaves tornaram os labirintos mais interessantes. (só se o participante as viu) |
| `q_guards` | Os guardas tornaram os labirintos mais interessantes. (só se o participante os viu) |
| `q_adaptive_fit` | Nos últimos labirintos, a dificuldade ajustou-se bem ao meu desempenho. (só com o bloco C) |
| `q_overall` | No geral, gostei da experiência. |
| `favourite_trial` | De qual dos labirintos do bloco A gostaste mais? |

Há ainda um comentário ou sugestão opcional.

As medidas pedidas no enunciado ficam assim cobertas:
- **Tempo até à saída**: `time_s`.
- **Tentativas e movimentos**: `moves`.
- **Entradas em becos**: `dead_end_entries`.
- **Perceção subjetiva da dificuldade**: `q_difficulty`.
- **Satisfação e envolvimento**: `q_enjoyment`, `q_replay`, `q_overall` e, pela negativa, `q_frustration`.

## 8. Plano de análise

```bash
python Experiments/analyze_playtests.py
```

O script gera em `Experiments/playtests/analysis/` as tabelas (`tabelas_playtests.md`) e os gráficos. Entram só as
tentativas feitas numa sessão e com o questionário respondido, sem o labirinto de treino.

- **Q1**:
  - Média da dificuldade percebida por nível.
  - Número de participantes que ordenaram os níveis como o modelo prevê (Fácil < Difícil, Fácil ≤ Médio ≤ Difícil).
  - Correlação de Spearman entre `q_difficulty` e `difficulty_score`.
- **Q2**:
  - Médias por gerador das cinco respostas e das medidas de navegação.
  - Contagem do labirinto preferido.
- **Q3**: correlações de Spearman entre a perceção e as medidas objetivas, por exemplo `q_lost` × `backtracks` e
  `q_difficulty` × `time_s`.
- **Q4**:
  - Respostas do questionário final.
  - Evolução do nível adaptativo e da dificuldade percebida ao longo do bloco C.

As respostas de Likert são ordinais e a amostra é pequena, por isso a análise é **descritiva**: médias, desvios-padrão,
medianas e correlações de Spearman. Um teste de Friedman (A e B) ou de Wilcoxon (Fácil × Difícil) só faz sentido com
pelo menos 8 a 12 participantes, e os resultados devem ser apresentados como indicativos.

## 9. Limitações e ameaças à validade

- **Amostra pequena e de conveniência.** Provavelmente são colegas com experiência em jogos, por isso os resultados
  não se generalizam a todos os jogadores. O questionário final regista a experiência prévia para se poder discutir
  este efeito.
- **Vista de cima.** O labirinto inteiro está sempre visível. A dificuldade depende sobretudo de planear o caminho e
  não da memória espacial, como aconteceria na primeira pessoa (por exemplo, no tutorial da Catlike Coding).
- **Ordem fixa dos blocos.** O cansaço e a aprendizagem acumulam-se de A para C. O contrabalançamento só equilibra a
  ordem dentro de cada bloco.
- **Bloco B mistura fatores.** Os níveis diferem em tamanho, *braid*, portas e guardas ao mesmo tempo. O bloco mostra
  se o modelo funciona como um todo, mas não o efeito de cada fator isolado.
- **Uma pergunta por conceito.** Cada conceito é medido com uma só pergunta e não com uma escala validada, por exemplo
  o GEQ (Game Experience Questionnaire), o que é adequado ao tamanho do estudo.
- **Presença do investigador.** Pode alterar o comportamento do participante. Mitigação: seguir o guião e não comentar
  durante o jogo.

## 10. Lista de verificação

- [ ] Projeto ou *build* testados antes das sessões (fazer uma sessão de ensaio com o código `P00` e depois apagar as
      linhas desse código dos três ficheiros)
- [ ] Código do participante correto e os quatro blocos ativos
- [ ] Consentimento lido e aceite
- [ ] Questionário final concluído
- [ ] CSV juntos em `Experiments/playtests/` e com commit feito
- [ ] `python Experiments/analyze_playtests.py` executado; tabelas e gráficos copiados para o capítulo 8 do relatório
