namespace AnaliseRedesColaboracao.Experimentos;

/// <summary>Funções estatísticas usadas na comparação de métricas e na medição de tempos.</summary>
public static class Estatistica
{
    /// <summary>Correlação de Spearman: correlação de Pearson entre os postos (empates recebem o posto médio).</summary>
    public static double CorrelacaoDeSpearman(IReadOnlyList<double> x, IReadOnlyList<double> y)
    {
        if (x.Count != y.Count)
            throw new ArgumentException("Os dois vetores precisam ter o mesmo tamanho.");
        if (x.Count < 2)
            return double.NaN;

        var rx = Postos(x);
        var ry = Postos(y);
        var mediaX = rx.Average();
        var mediaY = ry.Average();
        double covariancia = 0, varX = 0, varY = 0;
        for (var i = 0; i < rx.Length; i++)
        {
            covariancia += (rx[i] - mediaX) * (ry[i] - mediaY);
            varX += (rx[i] - mediaX) * (rx[i] - mediaX);
            varY += (ry[i] - mediaY) * (ry[i] - mediaY);
        }

        return varX == 0 || varY == 0 ? double.NaN : covariancia / Math.Sqrt(varX * varY);
    }

    private static double[] Postos(IReadOnlyList<double> valores)
    {
        var ordem = Enumerable.Range(0, valores.Count).OrderBy(i => valores[i]).ToArray();
        var postos = new double[valores.Count];
        for (var inicio = 0; inicio < ordem.Length;)
        {
            var fim = inicio;
            while (fim + 1 < ordem.Length && valores[ordem[fim + 1]] == valores[ordem[inicio]])
                fim++;
            var posto = (inicio + fim) / 2.0 + 1; // posto médio do grupo empatado
            for (var k = inicio; k <= fim; k++)
                postos[ordem[k]] = posto;
            inicio = fim + 1;
        }

        return postos;
    }

    /// <summary>Quantos dos <paramref name="k"/> primeiros de cada ranking aparecem nos dois.</summary>
    public static int SobreposicaoNoTopo(IReadOnlyList<string> rankingA, IReadOnlyList<string> rankingB, int k) =>
        rankingA.Take(k).Intersect(rankingB.Take(k), StringComparer.OrdinalIgnoreCase).Count();

    public static double Mediana(IReadOnlyList<double> valores)
    {
        var ordenados = valores.OrderBy(v => v).ToArray();
        var meio = ordenados.Length / 2;
        return ordenados.Length % 2 == 1 ? ordenados[meio] : (ordenados[meio - 1] + ordenados[meio]) / 2;
    }
}
