using AnaliseRedesColaboracao.Algorithms;
using AnaliseRedesColaboracao.Graph;

namespace AnaliseRedesColaboracao.Experimentos;

/// <summary>
/// Versões mais simples da intermediação, usadas só nos experimentos como base de comparação
/// (corretude e tempo) para o motor paralelo do projeto. Todas devolvem o valor normalizado em [0, 1].
/// </summary>
public static class AlgoritmosDeReferencia
{
    /// <summary>Algoritmo de Brandes em uma única thread: O(|V| * |E|).</summary>
    public static IReadOnlyDictionary<string, double> IntermediacaoSequencial(RedeCoautoria rede)
    {
        var grafo = GrafoIndexado.Criar(rede);
        var n = grafo.Quantidade;
        var bruta = new double[n];
        var distancia = new int[n];
        var sigma = new double[n];
        var delta = new double[n];
        var ordem = new int[n];

        for (var origem = 0; origem < n; origem++)
        {
            Array.Fill(distancia, -1);
            Array.Clear(sigma);
            Array.Clear(delta);
            distancia[origem] = 0;
            sigma[origem] = 1;
            ordem[0] = origem;
            int inicio = 0, fim = 1;
            while (inicio < fim)
            {
                var v = ordem[inicio++];
                foreach (var w in grafo.Adjacencia[v])
                {
                    if (distancia[w] < 0)
                    {
                        distancia[w] = distancia[v] + 1;
                        ordem[fim++] = w;
                    }

                    if (distancia[w] == distancia[v] + 1)
                        sigma[w] += sigma[v];
                }
            }

            for (var i = fim - 1; i > 0; i--) // do mais distante para o mais próximo
            {
                var w = ordem[i];
                foreach (var v in grafo.Adjacencia[w])
                    if (distancia[v] == distancia[w] - 1)
                        delta[v] += sigma[v] / sigma[w] * (1 + delta[w]);
                bruta[w] += delta[w];
            }
        }

        return Normalizar(grafo, bruta, pares: 2.0);
    }

    /// <summary>
    /// Cálculo direto da definição: para cada par (s, t) soma a fração de caminhos mínimos que passam por cada v.
    /// Guarda as distâncias e as contagens de caminhos de todos para todos: O(|V|^3) tempo e O(|V|^2) memória.
    /// Só serve para redes pequenas.
    /// </summary>
    public static IReadOnlyDictionary<string, double> IntermediacaoIngenua(RedeCoautoria rede)
    {
        var grafo = GrafoIndexado.Criar(rede);
        var n = grafo.Quantidade;
        var distancia = new int[n][];
        var caminhos = new double[n][];
        var ordem = new int[n];
        for (var s = 0; s < n; s++)
        {
            distancia[s] = new int[n];
            caminhos[s] = new double[n];
            Array.Fill(distancia[s], -1);
            distancia[s][s] = 0;
            caminhos[s][s] = 1;
            ordem[0] = s;
            int inicio = 0, fim = 1;
            while (inicio < fim)
            {
                var v = ordem[inicio++];
                foreach (var w in grafo.Adjacencia[v])
                {
                    if (distancia[s][w] < 0)
                    {
                        distancia[s][w] = distancia[s][v] + 1;
                        ordem[fim++] = w;
                    }

                    if (distancia[s][w] == distancia[s][v] + 1)
                        caminhos[s][w] += caminhos[s][v];
                }
            }
        }

        var bruta = new double[n];
        for (var s = 0; s < n; s++)
            for (var t = s + 1; t < n; t++)
            {
                if (distancia[s][t] < 0)
                    continue;
                for (var v = 0; v < n; v++)
                {
                    if (v == s || v == t || distancia[s][v] < 0 || distancia[v][t] < 0)
                        continue;
                    if (distancia[s][v] + distancia[v][t] == distancia[s][t])
                        bruta[v] += caminhos[s][v] * caminhos[v][t] / caminhos[s][t];
                }
            }

        return Normalizar(grafo, bruta, pares: 1.0); // cada par foi contado uma vez só
    }

    /// <summary>Sub-rede com as primeiras publicações, parando antes de passar de <paramref name="maximoDeAutores"/> autores.</summary>
    public static RedeCoautoria CriarSubRede(RedeCoautoria rede, int maximoDeAutores)
    {
        var sub = new RedeCoautoria();
        var novoId = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var publicacao in rede.Publicacoes)
        {
            var novos = publicacao.AutoresIds.Count(id => !novoId.ContainsKey(id));
            if (novoId.Count + novos > maximoDeAutores)
                continue;
            foreach (var id in publicacao.AutoresIds)
                if (!novoId.ContainsKey(id))
                    novoId[id] = sub.ObterOuCriarAutor(rede.ObterAutor(id)!.Nome).Id;
            sub.AdicionarPublicacao(publicacao.Titulo, publicacao.Ano, publicacao.Area,
                publicacao.AutoresIds.Select(id => novoId[id]).ToList());
        }

        return sub;
    }

    private static Dictionary<string, double> Normalizar(GrafoIndexado grafo, double[] bruta, double pares)
    {
        var n = grafo.Quantidade;
        var divisor = n > 2 ? (n - 1.0) * (n - 2.0) / 2.0 * pares : 1.0;
        var resultado = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < n; i++)
            resultado[grafo.Autores[i].Id] = bruta[i] / divisor;
        return resultado;
    }
}
