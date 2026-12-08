# Checklist geral de entregas - Trabalho Pratico de Algoritmos em Grafos

Organizacao baseada no enunciado do Trabalho Pratico 02/2026. Confirmar no Canvas a data e eventuais orientacoes complementares.

## Antes de desenvolver

- [x] Definir pergunta de pesquisa e recorte (area, instituicao, pais, periodo ou outro criterio). (pergunta em `docs/modelagem.md`; recorte: 6 periodicos, 2001 a 2015)
- [x] Escolher fonte/base de publicacoes e verificar licenca, cobertura e campos disponiveis. (MADStat; a licenca nao e declarada, ver `Data/README.md`)
- [x] Definir identificador de autor e estrategia de desambiguacao. (nome do autor; homonimos recebem numero na MADStat)
- [x] Formalizar a modelagem e justificar grafo, vertices, arestas, pesos e metadados.
- [x] Produzir diagrama UML da solucao. (`docs/UMLs/diagrama de classes v02.png`)
- [ ] Escrever plano de desenvolvimento e responsabilidades iniciais. (plano em `docs/modelagem.md`; responsabilidades dos 4 integrantes em `docs/grupo-e-responsabilidades.md`; falta confirmar o 5o integrante)

## Etapa 1 - Modelagem e planejamento da solucao

**Entregavel indicado no enunciado:** documento com descricao do problema, justificativa da modelagem e plano de desenvolvimento.

- [x] Contextualizacao do problema e motivacao.
- [x] Objetivos e perguntas que a ferramenta pretende responder.
- [x] Definicao formal dos vertices, arestas, direcao, pesos e atributos.
- [x] Justificativa da representacao escolhida e suas limitacoes.
- [x] Definicao dos algoritmos de grafos que serao implementados. (`docs/modelagem.md`, secao 4)
- [x] Diagrama UML e descricao das principais classes/estruturas. (v02 e `docs/modelagem.md`)
- [x] Plano de desenvolvimento, cronograma e divisao de responsabilidades. (falta confirmar o 5o integrante)

## Etapa 2 - Desenvolvimento da ferramenta

**Entregavel indicado no enunciado:** prototipo funcional com codigo versionado no Git.

- [x] Criar projeto em C# / .NET 10.
- [x] Implementar estrutura propria da rede de coautoria.
- [x] Implementar centralidade de grau.
- [x] Implementar componentes conexas.
- [x] Implementar uma primeira heuristica de comunidades.
- [x] Implementar relacoes entre areas e recortes temporais iniciais.
- [x] Criar menu minimo de console para o primeiro deploy.
- [x] Escolher e integrar base real de publicacoes. (MADStat, `Data/`)
- [x] Implementar importacao e validacao dos dados. (`Data/ImportadorCsv.cs`, `LeitorRData.cs`, `PreparadorMadStat.cs`)
- [x] Criar testes automatizados e validar casos de borda (centralidade, buscas, API, importacao, `.RData` e experimentos; faltam testes dedicados de comunidades e areas).
- [x] Comparar algoritmos e validar a qualidade dos resultados. (`dotnet run -- --experimentos`, modularidade)
- [x] Criar interface grafica com visualizacao dos resultados para a versao final (pagina web em `Web/`, `dotnet run -- --web`).
- [ ] Registrar evolucao no Git com commits individuais e frequentes. (pendente: todos os integrantes precisam de commits proprios no nucleo de grafos)
- [x] Avaliar desempenho com diferentes tamanhos de entrada. (`resultados-experimentos.md`; refazer na maquina usada no relatorio)

## Etapa 3 - Apresentacao e relatorio final

### Relatorio tecnico

- [x] Produzir artigo em LaTeX usando obrigatoriamente o template oficial da SBC.
- [x] Manter o relatorio entre 12 e 15 paginas. (conferir no Overleaf)
- [x] Incluir contextualizacao, problema e justificativa.
- [x] Incluir modelagem, diagrama UML e algoritmos.
- [x] Explicar implementacao e interface.
- [x] Apresentar base de dados, origem, limpeza e criterios de selecao.
- [x] Demonstrar telas, resultados e experimentos. (inserir as figuras)
- [x] Analisar complexidade e desempenho.
- [x] Discutir limitacoes e conclusoes.
- [x] Descrever a responsabilidade e a contribuicao efetiva de cada integrante.
- [x] Revisar referencias, figuras, tabelas e formatacao SBC.
- [x] Exportar o PDF final no Overleaf.

### Apresentacao e demonstracao

- [ ] Preparar slides.
- [ ] Preparar demonstracao funcional da ferramenta.
- [ ] Garantir participacao de todos os integrantes.
- [ ] Planejar apresentacao presencial de 20 minutos.
- [ ] Gravar video de 12 a 18 minutos, focado no funcionamento e nas funcionalidades produzidas por cada aluno.

### Repositorio e pacote final

- [ ] Manter historico de commits no Git; commits individuais serao avaliados.
- [x] Revisar README e instrucoes para executar o projeto.
- [ ] Conferir codigo-fonte completo.
- [ ] Conferir arquivo-fonte do relatorio (`.tex`).
- [ ] Conferir PDF do relatorio.
- [ ] Criar um unico `.zip` contendo codigo-fonte, `.tex` e PDF.
- [ ] Conferir no Canvas a data e fazer a entrega (apenas um integrante precisa enviar).

## Regras do enunciado para nao esquecer

- O grupo previsto no enunciado e de **5 alunos** (hoje ha 4 confirmados).
- A implementacao do problema deve usar **C#**.
- Todos os integrantes devem participar do desenvolvimento relacionado a algoritmos de grafos; nao basta ficar somente com relatorio, interface ou modelagem.
- Nao usar bibliotecas prontas para criacao/processamento do grafo (o enunciado cita NetworkX como exemplo proibido, exceto para comparacao de desempenho).
- O trabalho final deve apresentar interface grafica com resultados (pagina web em `Web/`, `dotnet run -- --web`); o menu de console nao substitui essa exigencia.
- A ausencia de qualquer item exigido pode resultar em nota zero, conforme observacao do enunciado.
