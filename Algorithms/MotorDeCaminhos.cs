namespace AnaliseRedesColaboracao.Algorithms;

/// <summary>
/// Resultado de uma passada de buscas em largura a partir de todos os autores.
/// Todos os vetores usam a numeração de <see cref="GrafoIndexado"/>.
/// </summary>
/// <param name="Proximidade">Proximidade normalizada (Wasserman-Faust) de cada autor.</param>
/// <param name="IntermediacaoBruta">Intermediação não normalizada, contando cada par (s, t) duas vezes (s→t e t→s). Vazio se não foi pedida.</param>
/// <param name="Alcancados">Quantidade de outros autores alcançáveis a partir de cada autor (tamanho da componente menos 1).</param>
/// <param name="SomaDistancias">Soma das distâncias de cada autor até os alcançáveis.</param>
/// <param name="Excentricidade">Maior distância de cada autor até um alcançável.</param>
internal sealed record ResultadoDoMotor(
    double[] Proximidade,
    double[] IntermediacaoBruta,
    int[] Alcancados,
    long[] SomaDistancias,
    int[] Excentricidade);

/// <summary>
/// Faz, em uma única passada, uma busca em largura a partir de cada autor e extrai dela:
/// proximidade, excentricidade e soma de distâncias e, opcionalmente, a intermediação (algoritmo de Brandes).
/// <para>
/// Como são <c>n</c> buscas independentes, elas são divididas em um número FIXO de blocos
/// (<see cref="Blocos"/>) processados em paralelo. Cada bloco acumula seu próprio resultado parcial e os
/// parciais são somados sempre na mesma ordem, então o resultado é idêntico em qualquer máquina,
/// com qualquer número de núcleos (somas de números reais dependem da ordem das parcelas).
/// </para>
/// Custo: O(|V| * (|V| + |E|)) de tempo, dividido entre os núcleos disponíveis.
/// </summary>
internal static class MotorDeCaminhos
{
    private const int Blocos = 16;

    public static ResultadoDoMotor Executar(GrafoIndexado grafo, bool calcularIntermediacao)
    {
        var n = grafo.Quantidade;
        var proximidade = new double[n];
        var alcancados = new int[n];
        var somaDistancias = new long[n];
        var excentricidade = new int[n];
        var parciais = new double[Blocos][];

        var opcoes = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount) };
        Parallel.For(0, Blocos, opcoes, bloco =>
        {
            // Fontes bloco, bloco + Blocos, bloco + 2 * Blocos...: distribui bem componentes grandes e pequenas.
            parciais[bloco] = ProcessarBloco(
                grafo, bloco, calcularIntermediacao, proximidade, alcancados, somaDistancias, excentricidade);
        });

        var bruta = Array.Empty<double>();
        if (calcularIntermediacao)
        {
            bruta = new double[n];
            for (var bloco = 0; bloco < Blocos; bloco++) // ordem fixa => resultado reprodutível
            {
                var parcial = parciais[bloco];
                for (var i = 0; i < n; i++)
                    bruta[i] += parcial[i];
            }
        }

        return new ResultadoDoMotor(proximidade, bruta, alcancados, somaDistancias, excentricidade);
    }

    private static double[] ProcessarBloco(
        GrafoIndexado grafo,
        int bloco,
        bool calcularIntermediacao,
        double[] proximidade,
        int[] alcancados,
        long[] somaDistancias,
        int[] excentricidade)
    {
        var n = grafo.Quantidade;
        var adjacencia = grafo.Adjacencia;

        var dist = new int[n];
        Array.Fill(dist, -1);
        var ordem = new int[n];
        var parcial = calcularIntermediacao ? new double[n] : [];
        var sigma = calcularIntermediacao ? new double[n] : []; // nº de caminhos mínimos da fonte até cada vértice
        var coeficiente = calcularIntermediacao ? new double[n] : []; // (1 + delta[w]) / sigma[w]

        for (var origem = bloco; origem < n; origem += Blocos)
        {
            // ---- Fase 1: BFS (e contagem de caminhos mínimos, se pedida) ----
            ordem[0] = origem;
            dist[origem] = 0;
            if (calcularIntermediacao)
                sigma[origem] = 1;

            var inicio = 0;
            var fim = 1;
            long soma = 0;

            while (inicio < fim)
            {
                var v = ordem[inicio++];
                var proxima = dist[v] + 1;
                var vizinhos = adjacencia[v];

                if (calcularIntermediacao)
                {
                    var sigmaV = sigma[v];
                    foreach (var w in vizinhos)
                    {
                        if (dist[w] < 0)
                        {
                            dist[w] = proxima;
                            ordem[fim++] = w;
                            soma += proxima;
                        }

                        if (dist[w] == proxima)
                            sigma[w] += sigmaV;
                    }
                }
                else
                {
                    foreach (var w in vizinhos)
                    {
                        if (dist[w] < 0)
                        {
                            dist[w] = proxima;
                            ordem[fim++] = w;
                            soma += proxima;
                        }
                    }
                }
            }

            var alcancadosDaOrigem = fim - 1;
            alcancados[origem] = alcancadosDaOrigem;
            somaDistancias[origem] = soma;
            excentricidade[origem] = dist[ordem[fim - 1]]; // o último da fila é o mais distante
            proximidade[origem] = alcancadosDaOrigem == 0 || n <= 1
                ? 0.0
                : (alcancadosDaOrigem / (double)(n - 1)) * (alcancadosDaOrigem / (double)soma);

            // ---- Fase 2 (Brandes): do mais distante ao mais próximo, acumula a dependência ----
            if (calcularIntermediacao)
            {
                for (var i = fim - 1; i >= 0; i--)
                {
                    var v = ordem[i];
                    var seguinte = dist[v] + 1;
                    var acumulado = 0.0;
                    foreach (var w in adjacencia[v])
                    {
                        if (dist[w] == seguinte)
                            acumulado += coeficiente[w];
                    }

                    var delta = sigma[v] * acumulado;
                    coeficiente[v] = (1.0 + delta) / sigma[v];
                    if (v != origem)
                        parcial[v] += delta;
                }
            }

            // ---- Limpa só o que foi tocado: o custo de cada fonte fica proporcional à sua componente ----
            for (var i = 0; i < fim; i++)
            {
                var v = ordem[i];
                dist[v] = -1;
                if (calcularIntermediacao)
                    sigma[v] = 0;
            }
        }

        return parcial;
    }

    /// <summary>
    /// Diâmetro e distância média da maior componente (em caso de empate, a que contém o autor de menor
    /// identificador), a partir do resultado do motor. Null se nenhum autor tem coautor.
    /// </summary>
    public static EstatisticasDeDistancia? ExtrairEstatisticas(GrafoIndexado grafo, ResultadoDoMotor resultado)
    {
        var n = grafo.Quantidade;
        var melhorOrigem = -1;
        var melhorAlcance = 0;
        for (var i = 0; i < n; i++)
        {
            if (resultado.Alcancados[i] > melhorAlcance) // estritamente maior: no empate vale o menor índice
            {
                melhorAlcance = resultado.Alcancados[i];
                melhorOrigem = i;
            }
        }

        if (melhorOrigem < 0)
            return null;

        // Membros da maior componente: tudo o que é alcançável a partir de melhorOrigem.
        var distancias = new int[n];
        var ordem = new int[n];
        var tamanho = grafo.BuscaEmLargura(melhorOrigem, distancias, ordem);

        var diametro = 0;
        long soma = 0;
        for (var k = 0; k < tamanho; k++)
        {
            var autor = ordem[k];
            diametro = Math.Max(diametro, resultado.Excentricidade[autor]);
            soma += resultado.SomaDistancias[autor];
        }

        // Cada par ordenado (s, t), s != t, aparece uma vez na soma.
        var pares = (double)tamanho * (tamanho - 1);
        return new EstatisticasDeDistancia(diametro, soma / pares, tamanho);
    }
}
