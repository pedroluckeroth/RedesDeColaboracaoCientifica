using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using AnaliseRedesColaboracao.Algorithms;
using AnaliseRedesColaboracao.Data;
using AnaliseRedesColaboracao.Domain;
using AnaliseRedesColaboracao.Graph;

namespace AnaliseRedesColaboracao.Experimentos;

/// <summary>
/// Experimentos de desempenho e de comparação de abordagens. Mede os algoritmos do projeto em redes de tamanhos
/// crescentes, compara cada um com uma versão de referência mais simples e grava um relatório em Markdown.
/// </summary>
public static class ExperimentosDeDesempenho
{
    private const int Repeticoes = 3;
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("pt-BR");

    public static void Executar(RedeCoautoria rede, FonteDados fonte, string caminhoSaida, TextWriter log)
    {
        var relatorio = new StringBuilder();
        relatorio.AppendLine("# Resultados dos experimentos");
        relatorio.AppendLine();
        relatorio.AppendLine($"Base: {fonte.Nome}" + (fonte.Recorte is null ? "" : $" ({fonte.Recorte})") + ".");
        relatorio.AppendLine();
        relatorio.AppendLine($"Máquina: {RuntimeInformation.OSDescription}, {Environment.ProcessorCount} processadores lógicos, {RuntimeInformation.FrameworkDescription}.");
        relatorio.AppendLine($"Cada tempo é a mediana de {Repeticoes} execuções, em milissegundos (exceto onde indicado). Os tempos dependem da máquina; o que importa é a proporção entre eles e a forma como crescem.");
        relatorio.AppendLine();

        log.WriteLine("Aquecendo (JIT)...");
        Centralidade.AnalisarCompleto(AlgoritmosDeReferencia.CriarSubRede(rede, 200));

        Escalabilidade(rede, relatorio, log);
        IntermediacaoEProximidade(rede, relatorio, log);
        EstruturasDeDados(rede, relatorio, log);
        ComparacaoDeMetricas(rede, relatorio, log);
        ComparacaoDeComunidades(rede, relatorio, log);
        Notas(relatorio);

        File.WriteAllText(caminhoSaida, relatorio.ToString(), new UTF8Encoding(false));
        log.WriteLine($"Relatório gravado em {caminhoSaida}");
    }

    // ---------- 1. Escalabilidade por período ----------

    private static void Escalabilidade(RedeCoautoria rede, StringBuilder md, TextWriter log)
    {
        log.WriteLine("1/5 Escalabilidade por período...");
        md.AppendLine("## 1. Crescimento do tempo com o tamanho da rede");
        md.AppendLine();
        md.AppendLine("Janelas cumulativas de anos (do primeiro ano da base até o ano indicado). Cada janela é uma rede maior que a anterior.");
        md.AppendLine();
        md.AppendLine("| Até | Autores | Arestas | Montar visão | Componentes | Comunidades (tempo) | Nº comunidades | Centralidades + distâncias |");
        md.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|");

        var anos = rede.Publicacoes.Select(p => p.Ano).ToList();
        if (anos.Count == 0)
        {
            md.AppendLine("| (base sem publicações) | | | | | | | |");
            md.AppendLine();
            return;
        }

        int primeiro = anos.Min(), ultimo = anos.Max();
        var fins = new List<int>();
        for (var ano = primeiro + 2; ano < ultimo; ano += 2)
            fins.Add(ano);
        fins.Add(ultimo);

        foreach (var fim in fins.Distinct())
        {
            var visao = rede.CriarVisaoTemporal(primeiro, fim);
            var tVisao = Medir(() => rede.CriarVisaoTemporal(primeiro, fim));
            var tComp = Medir(() => AnaliseRede.ObterComponentesConexas(visao));
            IReadOnlyList<IReadOnlyList<Autor>> comunidades = [];
            var tCom = Medir(() => comunidades = AnaliseRede.DetectarComunidadesPorPropagacaoDeRotulos(visao));
            var tCent = Medir(() => Centralidade.AnalisarCompleto(visao));
            md.AppendLine($"| {fim} | {Num(visao.Autores.Count)} | {Num(visao.Arestas.Count)} | {Ms(tVisao)} | {Ms(tComp)} | {Ms(tCom)} | {Num(comunidades.Count)} | {Ms(tCent)} |");
            log.WriteLine($"   até {fim}: {visao.Autores.Count} autores, centralidades em {Ms(tCent)} ms");
        }

        md.AppendLine();
        md.AppendLine("Componentes (BFS) e comunidades crescem de forma compatível com O(|E|). As centralidades crescem bem mais rápido, como esperado de um algoritmo que faz uma busca por autor, O(|V|·|E|).");
        md.AppendLine();
    }

    // ---------- 2. Intermediação: três abordagens ----------

    private static void IntermediacaoEProximidade(RedeCoautoria rede, StringBuilder md, TextWriter log)
    {
        log.WriteLine("2/5 Intermediação: ingênua x Brandes x motor paralelo...");
        md.AppendLine("## 2. Intermediação: três abordagens");
        md.AppendLine();
        md.AppendLine("- **Ingênua:** pela definição, somando a fração de caminhos mínimos de cada par, O(|V|³).");
        md.AppendLine("- **Brandes sequencial:** uma BFS por autor com acumulação de dependências, O(|V|·|E|), uma thread.");
        md.AppendLine("- **Motor do projeto:** Brandes com as fontes divididas em blocos fixos, em paralelo, somando em ordem fixa (resultado reprodutível).");
        md.AppendLine();
        md.AppendLine("Em sub-redes formadas pelas primeiras publicações da base (a ingênua não cabe na rede toda; acima de 800 autores ela é medida uma única vez):");
        md.AppendLine();
        md.AppendLine("| Autores | Ingênua | Brandes sequencial | Motor paralelo | Maior diferença entre os resultados |");
        md.AppendLine("|---:|---:|---:|---:|---:|");
        var total = rede.Autores.Count;
        foreach (var limite in new[] { 200, 400, 800, 1600 }.Where(l => l <= total || l == 200))
        {
            var sub = AlgoritmosDeReferencia.CriarSubRede(rede, limite);
            IReadOnlyDictionary<string, double> a = new Dictionary<string, double>(), b = a, c = a;
            var tA = Medir(() => a = AlgoritmosDeReferencia.IntermediacaoIngenua(sub), repeticoes: sub.Autores.Count > 800 ? 1 : Repeticoes);
            var tB = Medir(() => b = AlgoritmosDeReferencia.IntermediacaoSequencial(sub));
            var tC = Medir(() => c = Centralidade.CalcularIntermediacao(sub));
            var diferenca = Math.Max(MaiorDiferenca(a, b), MaiorDiferenca(a, c));
            md.AppendLine($"| {Num(sub.Autores.Count)} | {Ms(tA)} | {Ms(tB)} | {Ms(tC)} | {diferenca.ToString("E1", Cultura)} |");
            log.WriteLine($"   {sub.Autores.Count} autores: ingênua {Ms(tA)} ms, Brandes {Ms(tB)} ms, motor {Ms(tC)} ms");
        }

        md.AppendLine();
        md.AppendLine("Na rede completa:");
        md.AppendLine();
        IReadOnlyDictionary<string, double> seq = new Dictionary<string, double>(), par = seq;
        var tSeq = Medir(() => seq = AlgoritmosDeReferencia.IntermediacaoSequencial(rede));
        var tPar = Medir(() => par = Centralidade.CalcularIntermediacao(rede));
        var tTudo = Medir(() => Centralidade.AnalisarCompleto(rede));
        md.AppendLine("| Abordagem | Tempo (ms) |");
        md.AppendLine("|---|---:|");
        md.AppendLine($"| Brandes sequencial ({Num(total)} autores) | {Ms(tSeq)} |");
        md.AppendLine($"| Motor paralelo, só intermediação | {Ms(tPar)} |");
        md.AppendLine($"| Motor paralelo, tudo de uma vez (grau, proximidade, intermediação, diâmetro, distância média) | {Ms(tTudo)} |");
        md.AppendLine();
        var aceleracao = tPar > 0 ? tSeq / tPar : double.NaN;
        md.AppendLine($"Maior diferença entre sequencial e paralelo: {MaiorDiferenca(seq, par).ToString("E1", Cultura)}. " +
                      $"Aceleração do motor paralelo sobre o sequencial: {aceleracao.ToString("F1", Cultura)}x com {Environment.ProcessorCount} processadores lógicos.");
        md.AppendLine();
        log.WriteLine($"   rede completa: sequencial {Ms(tSeq)} ms, paralelo {Ms(tPar)} ms, completo {Ms(tTudo)} ms");
    }

    // ---------- 3. Estruturas de dados ----------

    private static void EstruturasDeDados(RedeCoautoria rede, StringBuilder md, TextWriter log)
    {
        log.WriteLine("3/5 Estruturas de dados (BFS)...");
        md.AppendLine("## 3. Estrutura de dados para as buscas em largura");
        md.AppendLine();
        const int origens = 200;
        var autores = rede.Autores.OrderBy(a => a.Id, StringComparer.OrdinalIgnoreCase).ToList();
        if (autores.Count == 0)
        {
            md.AppendLine("(base sem autores)");
            md.AppendLine();
            return;
        }

        var sorteio = new Random(42);
        var ids = Enumerable.Range(0, Math.Min(origens, autores.Count)).Select(_ => autores[sorteio.Next(autores.Count)].Id).ToList();

        var tDicionario = Medir(() =>
        {
            foreach (var id in ids)
                BuscasRede.CalcularDistancias(rede, id);
        });

        GrafoIndexado grafo = null!;
        var tConstrucao = Medir(() => grafo = GrafoIndexado.Criar(rede));
        var distancias = new int[grafo.Quantidade];
        var ordem = new int[grafo.Quantidade];
        var indices = ids.Select(id => { grafo.TentarObterIndice(id, out var i); return i; }).ToList();
        var tIndexado = Medir(() =>
        {
            foreach (var origem in indices)
                grafo.BuscaEmLargura(origem, distancias, ordem);
        });

        md.AppendLine($"{ids.Count} buscas em largura a partir de autores sorteados (semente fixa), na rede completa.");
        md.AppendLine();
        md.AppendLine("| Abordagem | Tempo (ms) |");
        md.AppendLine("|---|---:|");
        md.AppendLine($"| Lista de adjacência em dicionários, resultado em dicionário (`BuscasRede.CalcularDistancias`) | {Ms(tDicionario)} |");
        md.AppendLine($"| Vetores de inteiros (`GrafoIndexado`), só as buscas | {Ms(tIndexado)} |");
        md.AppendLine($"| Vetores de inteiros: construir o índice uma vez | {Ms(tConstrucao)} |");
        md.AppendLine();
        md.AppendLine($"Mesmo com o custo de montar o índice, a versão com vetores é {(tIndexado > 0 ? (tDicionario / (tIndexado + tConstrucao)).ToString("F1", Cultura) : "-")}x mais rápida para esse volume de buscas. " +
                      "Por isso as métricas que fazem uma busca por autor usam o índice; consultas isoladas (um caminho mínimo) continuam usando a versão simples.");
        md.AppendLine();
    }

    // ---------- 4. Comparação de métricas ----------

    private static void ComparacaoDeMetricas(RedeCoautoria rede, StringBuilder md, TextWriter log)
    {
        log.WriteLine("4/5 Comparação de métricas...");
        md.AppendLine("## 4. As métricas de centralidade concordam entre si?");
        md.AppendLine();
        var ranking = Centralidade.AnalisarCompleto(rede).Ranking;
        if (ranking.Count < 3)
        {
            md.AppendLine("(rede pequena demais para comparar)");
            md.AppendLine();
            return;
        }

        var metricas = new (string Nome, Func<MetricasAutor, double> Valor)[]
        {
            ("Grau", m => m.Grau),
            ("Proximidade", m => m.Proximidade),
            ("Intermediação", m => m.Intermediacao),
        };

        md.AppendLine("Correlação de Spearman entre as métricas (todos os autores):");
        md.AppendLine();
        md.AppendLine("| | Grau | Proximidade | Intermediação |");
        md.AppendLine("|---|---:|---:|---:|");
        foreach (var linha in metricas)
        {
            var celulas = metricas.Select(coluna => Estatistica
                .CorrelacaoDeSpearman(ranking.Select(linha.Valor).ToList(), ranking.Select(coluna.Valor).ToList())
                .ToString("F2", Cultura));
            md.AppendLine($"| {linha.Nome} | {string.Join(" | ", celulas)} |");
        }

        md.AppendLine();
        const int k = 10;
        md.AppendLine($"Quantos autores aparecem ao mesmo tempo no top {k} de duas métricas:");
        md.AppendLine();
        md.AppendLine("| Par de métricas | Em comum |");
        md.AppendLine("|---|---:|");
        var topos = metricas.ToDictionary(
            m => m.Nome,
            m => (IReadOnlyList<string>)ranking.OrderByDescending(m.Valor).Select(r => r.Autor.Id).ToList());
        for (var i = 0; i < metricas.Length; i++)
            for (var j = i + 1; j < metricas.Length; j++)
                md.AppendLine($"| {metricas[i].Nome} x {metricas[j].Nome} | {Estatistica.SobreposicaoNoTopo(topos[metricas[i].Nome], topos[metricas[j].Nome], k)} de {k} |");
        md.AppendLine();
        md.AppendLine("Correlação alta mostra que as métricas medem coisas parecidas; a diferença entre elas aparece justamente no topo do ranking, onde a intermediação destaca autores que ligam grupos e o grau destaca quem tem mais coautores.");
        md.AppendLine();
    }

    // ---------- 5. Comunidades ----------

    private static void ComparacaoDeComunidades(RedeCoautoria rede, StringBuilder md, TextWriter log)
    {
        log.WriteLine("5/5 Comunidades...");
        md.AppendLine("## 5. Comunidades: comparação de abordagens");
        md.AppendLine();
        md.AppendLine("A modularidade (Q) mede o quanto os grupos têm mais ligações internas do que o esperado ao acaso. As componentes conexas servem de referência: são o agrupamento mais grosseiro possível.");
        md.AppendLine();
        md.AppendLine("| Abordagem | Grupos | Maior grupo | Grupos de 1 autor | Modularidade (Q) | Tempo (ms) |");
        md.AppendLine("|---|---:|---:|---:|---:|---:|");

        void Linha(string nome, Func<IReadOnlyList<IReadOnlyList<Autor>>> calcular)
        {
            IReadOnlyList<IReadOnlyList<Autor>> grupos = [];
            var tempo = Medir(() => grupos = calcular());
            var q = QualidadeDeComunidades.Modularidade(rede, grupos);
            md.AppendLine($"| {nome} | {Num(grupos.Count)} | {Num(grupos.Count == 0 ? 0 : grupos.Max(g => g.Count))} | {Num(grupos.Count(g => g.Count == 1))} | {q.ToString("F3", Cultura)} | {Ms(tempo)} |");
        }

        Linha("Componentes conexas (referência)", () => AnaliseRede.ObterComponentesConexas(rede));
        foreach (var iteracoes in new[] { 1, 3, 30 })
        {
            var n = iteracoes;
            Linha($"Propagação de rótulos, até {n} iteração(ões){(n == 30 ? " (padrão do projeto)" : "")}",
                () => AnaliseRede.DetectarComunidadesPorPropagacaoDeRotulos(rede, n));
        }

        md.AppendLine();
        var isolados = rede.Autores.Count(a => rede.ObterVizinhos(a.Id).Count == 0);
        md.AppendLine($"Q próximo de 1 indica grupos bem definidos. Quando a propagação de rótulos tem Q bem acima das componentes, ela está encontrando estrutura dentro das componentes grandes. Os grupos de 1 autor correspondem aos {Num(isolados)} autores isolados (sem coautor) da rede; o número de iterações mostra se o método já convergiu (quando Q e o número de grupos param de mudar).");
        md.AppendLine();
    }

    private static void Notas(StringBuilder md)
    {
        md.AppendLine("## Complexidade dos algoritmos usados");
        md.AppendLine();
        md.AppendLine("| Algoritmo | Custo | Observação |");
        md.AppendLine("|---|---|---|");
        md.AppendLine("| Componentes conexas (BFS) | O(\\|V\\| + \\|E\\|) | |");
        md.AppendLine("| Caminho mínimo entre dois autores (BFS) | O(\\|V\\| + \\|E\\|) | rede sem pesos nas distâncias |");
        md.AppendLine("| Proximidade, diâmetro, distância média | O(\\|V\\| · (\\|V\\| + \\|E\\|)) | uma BFS por autor |");
        md.AppendLine("| Intermediação (Brandes) | O(\\|V\\| · \\|E\\|) | a ingênua é O(\\|V\\|³) |");
        md.AppendLine("| Propagação de rótulos | O(k · \\|E\\|) | k iterações; heurística, o resultado depende da ordem de visita |");
        md.AppendLine("| Visão temporal | O(publicações no período · autores por publicação²) | reconstrói a rede |");
        md.AppendLine();
        md.AppendLine("## Limitações");
        md.AppendLine();
        md.AppendLine("- Os tempos foram medidos em uma única máquina, com poucas repetições; servem para comparar abordagens, não como valores absolutos.");
        md.AppendLine("- A paralelização depende do número de processadores; em uma máquina com um processador, o motor paralelo e o sequencial têm tempos parecidos.");
        md.AppendLine("- A comparação de comunidades usa só uma heurística; um método de otimização direta da modularidade seria o próximo passo.");
    }

    // ---------- utilitários ----------

    private static double Medir(Action acao, int repeticoes = Repeticoes)
    {
        var tempos = new List<double>();
        for (var i = 0; i < repeticoes; i++)
        {
            var relogio = Stopwatch.StartNew();
            acao();
            tempos.Add(relogio.Elapsed.TotalMilliseconds);
        }

        return Estatistica.Mediana(tempos);
    }

    private static double MaiorDiferenca(IReadOnlyDictionary<string, double> a, IReadOnlyDictionary<string, double> b) =>
        a.Count == 0 ? 0 : a.Max(par => Math.Abs(par.Value - b[par.Key]));

    private static string Ms(double valor) => valor < 10 ? valor.ToString("F1", Cultura) : Math.Round(valor).ToString("N0", Cultura);

    private static string Num(int valor) => valor.ToString("N0", Cultura);
}
