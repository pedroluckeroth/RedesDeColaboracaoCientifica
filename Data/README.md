# Base de dados: MADStat

## Fonte
**MADStat - Multi-Attribute Dataset on Statisticians**, de Pengsheng Ji, Jiashun Jin, Zheng Tracy Ke e Wanshan Li. Repositório: <https://github.com/ZhengTracyKe/MADStat>.

Como citar:

> Ji, P., Jin, J., Ke, Z. T., Li, W. (2022). Co-citation and Co-authorship Networks of Statisticians. *Journal of Business & Economic Statistics*, 40(2), 469-485. doi:10.1080/07350015.2021.1978469

**Licença:** o repositório não declara uma licença explícita. Para uso acadêmico, cite o artigo acima; confirme com o professor se for necessário algo mais formal.

## Recorte usado
- Periódicos: AoS, JASA, Bka, JRSSB, Bcs e AoAS.
- Anos: 2001 a 2015.
- Resultado: 7.640 artigos, 8.096 autores, 16.763 relações de coautoria, 636 componentes conexas (a maior com 6.427 autores).

O recorte existe porque a base completa deixa a interface lenta. Mudar o recorte é só rodar o script abaixo com outros parâmetros.

## Arquivo `madstat_estatistica_2001_2015.csv`
Linhas iniciadas por `#` são metadados (`fonte`, `url`, `citacao`, `recorte`, `rotulo_area`, `separador_autores`). Depois vem o cabeçalho e uma linha por artigo:

```
titulo,ano,area,autores
```

- `area` é o **periódico** (não uma área do conhecimento propriamente dita).
- `autores` são separados por `|`. Campos com vírgula ou aspas seguem o padrão CSV (RFC 4180).
- Linhas inválidas (ano ausente, sem autores, título vazio) são ignoradas e contadas; o programa mostra o total e os primeiros 20 problemas.

## Como regenerar
Baixe o MADStat (`git clone https://github.com/ZhengTracyKe/MADStat`) e rode, a partir da raiz do projeto:

```bash
dotnet run -- --preparar-madstat "<MADStat>/Ready-to-use data matrice/Full data" dados/madstat_estatistica_2001_2015.csv
```

Opções para mudar o recorte: `--periodicos AoS JASA ...`, `--ano-inicial 2001`, `--ano-final 2015`. As siglas válidas são as da coluna `shortName` da tabela de periódicos da MADStat.

A conversão é feita em C# (`Data/LeitorRData.cs` lê o formato `.RData` do R e `Data/PreparadorMadStat.cs` aplica o recorte), sem Python nem pacotes externos. Saída esperada: `7640 artigos, 8096 autores (0 com nome repetido...)`.

## Limitações
- Autores são identificados pelo nome. No MADStat os homônimos já vêm diferenciados por números no nome (ex.: "Min 1 Zhang"), o que evita fusões, mas não corrige uma pessoa aparecendo com grafias diferentes.
- A área ser o periódico limita análises temáticas.
- A detecção de comunidades por propagação de rótulos é heurística e gera muitas comunidades pequenas nesta rede (1.159).
