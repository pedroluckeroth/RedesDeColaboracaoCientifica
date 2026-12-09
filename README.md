# Análise de Redes de Colaboração Científica

**Integrantes**
- Pedro Henrique Gomes Lückeroth
- Pedro Henrique Oliveira Siqueira

Projeto acadêmico da disciplina **Algoritmos em Grafos** (C# / .NET 10), Tema 08.

Projeto academico da disciplina **Algoritmos em Grafos** (C# / .NET 10), Tema 08.

## Objetivo

Representar uma rede de coautoria academica e analisar seus autores, publicacoes, comunidades, areas de conhecimento e comportamento ao longo do tempo, sobre uma base real de publicacoes de estatistica (MADStat).

A modelagem adotada e uma projecao da rede de publicacoes para uma rede de autores:

- **Vertice:** um autor.
- **Aresta nao direcionada:** dois autores publicaram pelo menos um trabalho juntos.
- **Peso da aresta:** quantidade de publicacoes compartilhadas.
- **Metadados:** ano e area de conhecimento de cada publicacao compartilhada.

O cadastro de uma publicacao com `k` autores cria ou atualiza as relacoes entre todos os pares de coautores daquela publicacao.

## Funcionalidades

1. Resumo da rede: autores, publicacoes, arestas e componentes conexas.
2. Cadastro manual de publicacoes e autores (na interface web o cadastro vale so em memoria: nao e gravado no CSV e some ao reiniciar).
3. Ranking por centralidade de grau, com grau ponderado complementar.
4. Identificacao exploratoria de comunidades por propagacao de rotulos (*Label Propagation*), implementada no proprio projeto.
5. Relacao entre areas de conhecimento a partir de autores que publicaram em mais de uma area.
6. Evolucao anual da quantidade de autores ativos, publicacoes e relacoes de coautoria.
7. Recorte temporal para comparar a rede em um intervalo de anos.
8. Centralidade de proximidade (variante de Wasserman-Faust, valida para redes desconexas) e de intermediacao (algoritmo de Brandes).
9. Buscas em largura: distancias, caminho minimo entre dois autores, diametro e distancia media da maior componente, densidade e autores isolados.
10. Interface grafica no navegador: grafo interativo, recorte por periodo, ranking, caminho minimo, evolucao anual, areas e cadastro de publicacoes.
11. Importacao de CSV com validacao (linhas invalidas sao descartadas e reportadas) e conversao da base MADStat original (`.RData`) para CSV, tudo em C#.
12. Experimentos de desempenho e comparacao de abordagens, com relatorio em Markdown.

## Algoritmos e complexidade

Nos custos abaixo, V e o numero de autores, E o numero de relacoes de coautoria e k o numero de iteracoes.

| Problema | Algoritmo | Custo | Onde |
|---|---|---|---|
| Componentes conexas, caminho minimo em saltos | Busca em largura (BFS) | O(V + E) | `Algorithms/AnaliseRede.cs`, `BuscasRede.cs` |
| Distancias, diametro e distancia media | BFS a partir de cada autor | O(V (V + E)) | `Algorithms/MotorDeCaminhos.cs` |
| Autores com mais coautores e mais colaboracoes | Grau e forca | O(V + E) | `Algorithms/Centralidade.cs` |
| Autores proximos de todos | Proximidade (Wasserman-Faust) | O(V (V + E)) | `Algorithms/MotorDeCaminhos.cs` |
| Autores que ligam grupos | Intermediacao (Brandes) | O(V E) | `Algorithms/MotorDeCaminhos.cs` |
| Comunidades | Propagacao de rotulos | O(k E) | `Algorithms/AnaliseRede.cs` |
| Qualidade das comunidades | Modularidade de Newman | O(V + E) | `Algorithms/QualidadeDeComunidades.cs` |
| Conexoes entre areas | Pares de areas por autor | soma de (areas do autor)^2 | `Algorithms/AnaliseRede.cs` |
| Rede em um intervalo de anos | Visao temporal | O(publicacoes no periodo) | `Graph/RedeCoautoria.cs` |

A distancia entre dois autores conta saltos de coautoria (o peso mede intensidade, nao distancia), por isso a BFS basta para caminhos minimos e dispensa algoritmos de caminho com custos. Para desempenho, a rede vira antes das buscas um `GrafoIndexado` (autores numerados de 0 a n-1 e adjacencia em `int[][]`), e a mesma BFS por autor alimenta proximidade, intermediacao, diametro e distancia media. A intermediacao roda em paralelo com 16 blocos fixos e soma parcial em ordem fixa, entao o resultado e identico entre execucoes.

## Como executar

Com o SDK do .NET 10 instalado:

```bash
dotnet restore
dotnet run            # menu de console (a opcao 11 abre a interface grafica)
dotnet run -- --web   # abre direto a interface grafica no navegador
dotnet run -- --web --Data outra_base.csv   # usa outro CSV no mesmo formato
dotnet run -- --demo  # usa a amostra ficticia pequena, em vez da base real
dotnet run -- --experimentos [relatorio.md]   # mede desempenho e compara abordagens (leva uns 1 a 2 minutos)
dotnet run -- --preparar-madstat <pasta "Full data"> <saida.csv>   # regenera o CSV a partir da MADStat original
```

Sem argumentos, o programa carrega a base real `Data/madstat_estatistica_2001_2015.csv`, procurada ao lado do executavel e subindo as pastas a partir da pasta atual (por isso funciona com `dotnet run` na raiz do projeto e no Visual Studio). Se o arquivo nao for encontrado, avisa e cai na amostra ficticia.

A interface grafica e uma pagina web servida pelo proprio programa em `http://localhost:5080/` (se a porta estiver ocupada, usa a proxima livre). Ela usa apenas `HttpListener`, que ja vem no .NET, e uma pagina HTML sem bibliotecas externas: o layout do grafo (forcas de Fruchterman-Reingold) e os graficos sao implementados no proprio projeto. Os calculos continuam todos em C#; a pagina so exibe os resultados que o servidor entrega em JSON.

Para compilar em modo Release:

```bash
dotnet build --configuration Release
```

## Testes

```bash
dotnet test tests/AnaliseRedesColaboracao.Tests/AnaliseRedesColaboracao.Tests.csproj
```

Os testes (xUnit) usam redes pequenas com resultado calculado a mao (caminho, estrela, ciclo, clique), casos de borda (rede vazia, autor isolado, rede desconexa, autor inexistente), recortes temporais e uma comparacao da intermediacao de Brandes com uma implementacao ingenua em redes aleatorias. Tambem cobrem a API web, o leitor de `.RData`, o preparador da MADStat e os experimentos. Ainda faltam testes dedicados para comunidades e conexoes entre areas.

## Base de dados

A base real e o **MADStat** (Ji, Jin, Ke e Li, JBES 2022), um conjunto de publicacoes de estatistica. Usamos o recorte de seis periodicos (AoS, JASA, Bka, JRSSB, Bcs, AoAS) entre 2001 e 2015: 7.640 artigos, 8.096 autores, 16.763 relacoes de coautoria e 636 componentes conexas. Aqui a "area" de cada publicacao e o periodico. Fonte, citacao, formato do CSV, como regenerar (`dotnet run -- --preparar-madstat ...`, tudo em C#) e limitacoes estao em [`Data/README.md`](Data/README.md).

A amostra de oito publicacoes **ficticias** continua disponivel com `--demo`, apenas para demonstracao e testes; nao deve ser apresentada como producao cientifica real.

## Experimentos e desempenho

`dotnet run -- --experimentos` roda os experimentos na base carregada e grava um relatorio em Markdown (por padrao `resultados-experimentos.md`). Um exemplo gerado com a base real esta em [`resultados-experimentos.md`](resultados-experimentos.md); os tempos dependem da maquina, entao refaca a medicao na maquina usada no relatorio. O relatorio traz:

1. **Crescimento com o tamanho da rede:** tempos de componentes, comunidades e centralidades em janelas cumulativas de anos.
2. **Intermediacao em tres abordagens:** ingenua O(V^3), Brandes sequencial e o motor paralelo do projeto, com a maior diferenca numerica entre os resultados.
3. **Estrutura de dados:** buscas em largura com dicionarios x vetores de inteiros.
4. **Metricas entre si:** correlacao de Spearman e sobreposicao do top 10 entre grau, proximidade e intermediacao.
5. **Comunidades:** propagacao de rotulos (1, 3 e 30 iteracoes) contra componentes conexas, avaliadas por modularidade.

O codigo esta em `Experimentos/` e a modularidade em `Algorithms/QualidadeDeComunidades.cs`.

## Restricoes e cuidados metodologicos

- As estruturas de grafo e os algoritmos estao implementados no projeto, usando colecoes basicas do .NET. Nenhuma biblioteca pronta de processamento de grafos e utilizada.
- A propagacao de rotulos e uma heuristica de deteccao de comunidades. Os resultados podem variar conforme a estrutura da rede e nao devem ser tratados como uma particao definitiva ou prova de comunidades sociais reais.
- O ranking ordena por intermediacao e mostra tambem grau, forca e proximidade. Em redes desconexas a proximidade usa a formula de Wasserman-Faust.
- A identificacao de autores e feita pelo nome. No MADStat os nomes ja vem desambiguados pelos autores da base (homonimos recebem um numero, como "Min 1 Zhang"), mas isso nao e perfeito. Em outras bases, deve-se priorizar um identificador persistente (por exemplo, ORCID ou identificador da propria fonte) para evitar confundir homonimos ou duplicar autores.
- O recorte temporal reconstrói a rede a partir das publicacoes dentro do intervalo informado. Assim, o grau e as demais metricas sao recalculados para aquele periodo.
- O menu de console continua disponivel como prototipo, e a interface grafica web (`dotnet run -- --web`) apresenta os resultados visualmente, como pede o enunciado. Para redes muito grandes, o grafo exibe apenas os N autores de maior metrica (controle "Autores exibidos"), porque desenhar milhares de vertices deixaria a leitura inviavel; as metricas sao sempre calculadas sobre a rede inteira.

## Estrutura do projeto

```text
AnaliseRedesColaboracao/
|-- Algorithms/
|   |-- AnaliseRede.cs
|   |-- BuscasRede.cs
|   |-- Centralidade.cs
|   |-- GrafoIndexado.cs
|   |-- MotorDeCaminhos.cs
|   `-- QualidadeDeComunidades.cs
|-- Experimentos/
|   |-- AlgoritmosDeReferencia.cs
|   |-- Estatistica.cs
|   `-- ExperimentosDeDesempenho.cs
|-- Console/
|   `-- MenuConsole.cs
|-- Data/
|   |-- BaseDeDados.cs
|   |-- DadosExemplo.cs
|   |-- FonteDados.cs
|   |-- ImportadorCsv.cs
|   |-- LeitorRData.cs
|   |-- PreparadorMadStat.cs
|   |-- README.md
|   `-- madstat_estatistica_2001_2015.csv
|-- Web/
|   |-- ApiRede.cs
|   |-- ServidorWeb.cs
|   `-- wwwroot/index.html
|-- Domain/
|   |-- Autor.cs
|   `-- Publicacao.cs
|-- Graph/
|   |-- ArestaCoautoria.cs
|   `-- RedeCoautoria.cs
|-- tests/
|   `-- AnaliseRedesColaboracao.Tests/
|-- docs/
|   |-- UMLs/
|   |-- checklist-entregas.md
|   |-- grupo-e-responsabilidades.md
|   `-- modelagem.md
|-- resultados-experimentos.md
|-- .github/workflows/dotnet.yml
|-- AnaliseRedesColaboracao.csproj
|-- Program.cs
`-- README.md
```

O workflow em `.github/workflows/dotnet.yml` executa restore e build com .NET 10 a cada push ou pull request para `main`.

## Limitacoes e proximas evolucoes

- A "area" na base real e o periodico, pois a MADStat nao traz area tematica.
- Identificadores persistentes de autores (a base atual so permite identificar por nome).
- A propagacao de rotulos e heuristica e gera muitas comunidades pequenas (1.159 na base real); comparar com um metodo que otimize a modularidade diretamente.
- Testes automatizados para comunidades e filtros temporais.
- Gravar no CSV as publicacoes cadastradas pela interface.
- Metricas e analises por area ou instituicao.