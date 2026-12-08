# Resultados dos experimentos

Base: MADStat - Multi-Attribute Dataset on Statisticians (Ji, Jin, Ke e Li) (periodicos AoS, JASA, Bka, JRSSB, Bcs, AoAS; anos 2001 a 2015).

Máquina: Microsoft Windows 10.0.26300, 12 processadores lógicos, .NET 10.0.14.
Cada tempo é a mediana de 3 execuções, em milissegundos (exceto onde indicado). Os tempos dependem da máquina; o que importa é a proporção entre eles e a forma como crescem.

## 1. Crescimento do tempo com o tamanho da rede

Janelas cumulativas de anos (do primeiro ano da base até o ano indicado). Cada janela é uma rede maior que a anterior.

| Até | Autores | Arestas | Montar visão | Componentes | Comunidades (tempo) | Nº comunidades | Centralidades + distâncias |
|---|---:|---:|---:|---:|---:|---:|---:|
| 2003 | 1.912 | 2.313 | 24 | 3,3 | 33 | 560 | 15 |
| 2005 | 2.745 | 3.779 | 70 | 5,2 | 41 | 698 | 39 |
| 2007 | 3.676 | 5.575 | 68 | 11 | 33 | 827 | 96 |
| 2009 | 4.738 | 8.105 | 136 | 11 | 49 | 927 | 209 |
| 2011 | 5.893 | 10.872 | 258 | 14 | 114 | 1.039 | 401 |
| 2013 | 6.955 | 13.603 | 362 | 16 | 110 | 1.111 | 560 |
| 2015 | 8.096 | 16.763 | 511 | 19 | 172 | 1.159 | 901 |

Componentes (BFS) e comunidades crescem de forma compatível com O(|E|). As centralidades crescem bem mais rápido, como esperado de um algoritmo que faz uma busca por autor, O(|V|·|E|).

## 2. Intermediação: três abordagens

- **Ingênua:** pela definição, somando a fração de caminhos mínimos de cada par, O(|V|³).
- **Brandes sequencial:** uma BFS por autor com acumulação de dependências, O(|V|·|E|), uma thread.
- **Motor do projeto:** Brandes com as fontes divididas em blocos fixos, em paralelo, somando em ordem fixa (resultado reprodutível).

Em sub-redes formadas pelas primeiras publicações da base (a ingênua não cabe na rede toda; acima de 800 autores ela é medida uma única vez):

| Autores | Ingênua | Brandes sequencial | Motor paralelo | Maior diferença entre os resultados |
|---:|---:|---:|---:|---:|
| 200 | 0,6 | 0,2 | 0,2 | 0,0E+000 |
| 400 | 9,9 | 1,0 | 0,6 | 3,5E-018 |
| 800 | 550 | 16 | 3,9 | 2,3E-015 |
| 1.600 | 8.309 | 109 | 22 | 2,7E-015 |

Na rede completa:

| Abordagem | Tempo (ms) |
|---|---:|
| Brandes sequencial (8.096 autores) | 4.031 |
| Motor paralelo, só intermediação | 876 |
| Motor paralelo, tudo de uma vez (grau, proximidade, intermediação, diâmetro, distância média) | 1.064 |

Maior diferença entre sequencial e paralelo: 4,3E-016. Aceleração do motor paralelo sobre o sequencial: 4,6x com 12 processadores lógicos.

## 3. Estrutura de dados para as buscas em largura

200 buscas em largura a partir de autores sorteados (semente fixa), na rede completa.

| Abordagem | Tempo (ms) |
|---|---:|
| Lista de adjacência em dicionários, resultado em dicionário (`BuscasRede.CalcularDistancias`) | 3.483 |
| Vetores de inteiros (`GrafoIndexado`), só as buscas | 41 |
| Vetores de inteiros: construir o índice uma vez | 16 |

Mesmo com o custo de montar o índice, a versão com vetores é 61,6x mais rápida para esse volume de buscas. Por isso as métricas que fazem uma busca por autor usam o índice; consultas isoladas (um caminho mínimo) continuam usando a versão simples.

## 4. As métricas de centralidade concordam entre si?

Correlação de Spearman entre as métricas (todos os autores):

| | Grau | Proximidade | Intermediação |
|---|---:|---:|---:|
| Grau | 1,00 | 0,53 | 0,67 |
| Proximidade | 0,53 | 1,00 | 0,43 |
| Intermediação | 0,67 | 0,43 | 1,00 |

Quantos autores aparecem ao mesmo tempo no top 10 de duas métricas:

| Par de métricas | Em comum |
|---|---:|
| Grau x Proximidade | 4 de 10 |
| Grau x Intermediação | 6 de 10 |
| Proximidade x Intermediação | 7 de 10 |

Correlação alta mostra que as métricas medem coisas parecidas; a diferença entre elas aparece justamente no topo do ranking, onde a intermediação destaca autores que ligam grupos e o grau destaca quem tem mais coautores.

## 5. Comunidades: comparação de abordagens

A modularidade (Q) mede o quanto os grupos têm mais ligações internas do que o esperado ao acaso. As componentes conexas servem de referência: são o agrupamento mais grosseiro possível.

| Abordagem | Grupos | Maior grupo | Grupos de 1 autor | Modularidade (Q) | Tempo (ms) |
|---|---:|---:|---:|---:|---:|
| Componentes conexas (referência) | 636 | 6.427 | 192 | 0,169 | 21 |
| Propagação de rótulos, até 1 iteração(ões) | 1.231 | 336 | 208 | 0,761 | 34 |
| Propagação de rótulos, até 3 iteração(ões) | 1.160 | 361 | 192 | 0,781 | 98 |
| Propagação de rótulos, até 30 iteração(ões) (padrão do projeto) | 1.159 | 361 | 192 | 0,781 | 125 |

Q próximo de 1 indica grupos bem definidos. Quando a propagação de rótulos tem Q bem acima das componentes, ela está encontrando estrutura dentro das componentes grandes. Os grupos de 1 autor correspondem aos 192 autores isolados (sem coautor) da rede; o número de iterações mostra se o método já convergiu (quando Q e o número de grupos param de mudar).

## Complexidade dos algoritmos usados

| Algoritmo | Custo | Observação |
|---|---|---|
| Componentes conexas (BFS) | O(\|V\| + \|E\|) | |
| Caminho mínimo entre dois autores (BFS) | O(\|V\| + \|E\|) | rede sem pesos nas distâncias |
| Proximidade, diâmetro, distância média | O(\|V\| · (\|V\| + \|E\|)) | uma BFS por autor |
| Intermediação (Brandes) | O(\|V\| · \|E\|) | a ingênua é O(\|V\|³) |
| Propagação de rótulos | O(k · \|E\|) | k iterações; heurística, o resultado depende da ordem de visita |
| Visão temporal | O(publicações no período · autores por publicação²) | reconstrói a rede |

## Limitações

- Os tempos foram medidos em uma única máquina, com poucas repetições; servem para comparar abordagens, não como valores absolutos.
- A paralelização depende do número de processadores; em uma máquina com um processador, o motor paralelo e o sequencial têm tempos parecidos.
- A comparação de comunidades usa só uma heurística; um método de otimização direta da modularidade seria o próximo passo.
