using AnaliseRedesColaboracao.Domain;
using AnaliseRedesColaboracao.Graph;

namespace AnaliseRedesColaboracao.Algorithms;

/// <summary>
/// Resumo estrutural da rede: tamanho das componentes conexas e densidade.
/// </summary>
/// <param name="QuantidadeComponentes">Número de componentes conexas (autores isolados contam como componentes).</param>
/// <param name="TamanhoMaiorComponente">Número de autores da maior componente.</param>
/// <param name="AutoresIsolados">Autores sem nenhum coautor.</param>
/// <param name="FracaoNaMaiorComponente">Parcela dos autores que está na maior componente (0 a 1).</param>
/// <param name="Densidade">2|E| / (n(n-1)): fração das arestas possíveis que existem (0 a 1).</param>
public sealed record ResumoEstrutural(
    int QuantidadeComponentes,
    int TamanhoMaiorComponente,
    int AutoresIsolados,
    double FracaoNaMaiorComponente,
    double Densidade);

/// <summary>
/// Distâncias dentro da maior componente conexa.
/// </summary>
/// <param name="Diametro">Maior distância (em saltos) entre dois autores da componente.</param>
/// <param name="DistanciaMedia">Média das distâncias entre todos os pares de autores da componente.</param>
/// <param name="AutoresNaComponente">Tamanho da componente analisada.</param>
public sealed record EstatisticasDeDistancia(
    int Diametro,
    double DistanciaMedia,
    int AutoresNaComponente);

/// <summary>
/// Buscas na rede de coautoria: distâncias, caminhos mínimos e estatísticas de distância.
/// Todas usam busca em largura (BFS), pois o grafo é tratado sem pesos nessas consultas:
/// a distância entre dois autores é o número mínimo de coautorias que os separa.
/// </summary>
public static class BuscasRede
{
    /// <summary>
    /// Distância (em saltos) da origem até todos os autores alcançáveis, indexada pelo
    /// identificador do autor. A própria origem aparece com distância 0; autores em
    /// outras componentes não aparecem. Custo: O(|V| + |E|).
    /// </summary>
    public static IReadOnlyDictionary<string, int> CalcularDistancias(RedeCoautoria rede, string origemId)
    {
        var grafo = GrafoIndexado.Criar(rede);
        var origem = ObterIndiceOuFalhar(grafo, origemId, nameof(origemId));

        var distancias = new int[grafo.Quantidade];
        var ordem = new int[grafo.Quantidade];
        var alcancados = grafo.BuscaEmLargura(origem, distancias, ordem);

        var resultado = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < alcancados; i++)
            resultado[grafo.Autores[ordem[i]].Id] = distancias[ordem[i]];

        return resultado;
    }

    /// <summary>
    /// Distância mínima entre dois autores, ou null se estiverem em componentes diferentes.
    /// </summary>
    public static int? ObterDistancia(RedeCoautoria rede, string origemId, string destinoId)
    {
        var caminho = ObterCaminhoMinimo(rede, origemId, destinoId);
        return caminho is null ? null : caminho.Count - 1;
    }

    /// <summary>
    /// Um caminho mínimo entre dois autores, do primeiro ao último (ambos incluídos),
    /// ou null se não houver caminho. Se origem e destino forem o mesmo autor, devolve
    /// uma lista com ele. Pode haver vários caminhos de mesmo tamanho; como os vizinhos
    /// são visitados em ordem de identificador, o resultado é sempre o mesmo.
    /// </summary>
    public static IReadOnlyList<Autor>? ObterCaminhoMinimo(RedeCoautoria rede, string origemId, string destinoId)
    {
        var grafo = GrafoIndexado.Criar(rede);
        var origem = ObterIndiceOuFalhar(grafo, origemId, nameof(origemId));
        var destino = ObterIndiceOuFalhar(grafo, destinoId, nameof(destinoId));

        var n = grafo.Quantidade;
        var anterior = new int[n];
        Array.Fill(anterior, -1);
        var visitado = new bool[n];
        var fila = new Queue<int>();

        visitado[origem] = true;
        fila.Enqueue(origem);

        while (fila.Count > 0 && !visitado[destino])
        {
            var atual = fila.Dequeue();
            foreach (var vizinho in grafo.Adjacencia[atual])
            {
                if (visitado[vizinho])
                    continue;

                visitado[vizinho] = true;
                anterior[vizinho] = atual;
                fila.Enqueue(vizinho);
            }
        }

        if (!visitado[destino])
            return null;

        // Reconstrói o caminho do destino até a origem e inverte.
        var caminho = new List<Autor>();
        for (var atual = destino; atual != -1; atual = anterior[atual])
            caminho.Add(grafo.Autores[atual]);

        caminho.Reverse();
        return caminho;
    }

    /// <summary>
    /// Tamanho das componentes, autores isolados e densidade da rede.
    /// A contagem de componentes usa a BFS de <see cref="AnaliseRede.ObterComponentesConexas"/>.
    /// </summary>
    public static ResumoEstrutural ObterResumoEstrutural(RedeCoautoria rede)
    {
        var componentes = AnaliseRede.ObterComponentesConexas(rede);
        var n = rede.Autores.Count;
        var arestas = rede.Arestas.Count;

        var maior = componentes.Count == 0 ? 0 : componentes.Max(componente => componente.Count);
        var isolados = componentes.Count(componente => componente.Count == 1);
        var fracao = n == 0 ? 0.0 : maior / (double)n;
        var densidade = n < 2 ? 0.0 : 2.0 * arestas / ((double)n * (n - 1));

        return new ResumoEstrutural(componentes.Count, maior, isolados, fracao, densidade);
    }

    /// <summary>
    /// Diâmetro e distância média dentro da maior componente conexa (as distâncias entre
    /// componentes diferentes são infinitas e por isso ficam de fora). Retorna null se a rede
    /// não tiver nenhuma aresta. Em caso de empate no tamanho, usa a componente que contém o
    /// autor de menor identificador.
    /// Custo: O(|V| * (|V| + |E|)), uma BFS por vértice da componente.
    /// </summary>
    public static EstatisticasDeDistancia? CalcularEstatisticasDeDistancia(RedeCoautoria rede)
    {
        var grafo = GrafoIndexado.Criar(rede);
        var n = grafo.Quantidade;
        if (n == 0)
            return null;

        var distancias = new int[n];
        var ordem = new int[n];

        // Encontra a maior componente: uma BFS por componente ainda não visitada.
        var marcado = new bool[n];
        var melhorOrigem = -1;
        var melhorTamanho = 0;

        for (var i = 0; i < n; i++)
        {
            if (marcado[i])
                continue;

            var tamanho = grafo.BuscaEmLargura(i, distancias, ordem);
            for (var k = 0; k < tamanho; k++)
                marcado[ordem[k]] = true;

            if (tamanho > melhorTamanho)
            {
                melhorTamanho = tamanho;
                melhorOrigem = i;
            }
        }

        if (melhorTamanho < 2)
            return null;

        // Vértices da maior componente.
        var tamanhoComponente = grafo.BuscaEmLargura(melhorOrigem, distancias, ordem);
        var membros = new int[tamanhoComponente];
        Array.Copy(ordem, membros, tamanhoComponente);

        var diametro = 0;
        long somaDistancias = 0;

        foreach (var origem in membros)
        {
            var alcancados = grafo.BuscaEmLargura(origem, distancias, ordem);
            for (var k = 1; k < alcancados; k++)
            {
                var distancia = distancias[ordem[k]];
                somaDistancias += distancia;
                if (distancia > diametro)
                    diametro = distancia;
            }
        }

        // Cada par ordenado (s, t) com s != t foi somado uma vez.
        var pares = (double)tamanhoComponente * (tamanhoComponente - 1);
        return new EstatisticasDeDistancia(diametro, somaDistancias / pares, tamanhoComponente);
    }

    private static int ObterIndiceOuFalhar(GrafoIndexado grafo, string autorId, string nomeParametro)
    {
        if (!grafo.TentarObterIndice(autorId, out var indice))
            throw new ArgumentException($"O autor '{autorId}' não existe na rede.", nomeParametro);

        return indice;
    }
}
