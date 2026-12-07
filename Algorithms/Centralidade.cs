using AnaliseRedesColaboracao.Domain;
using AnaliseRedesColaboracao.Graph;

namespace AnaliseRedesColaboracao.Algorithms;

/// <summary>
/// Conjunto completo de métricas de centralidade de um autor.
/// </summary>
/// <param name="Grau">Número de colaboradores distintos.</param>
/// <param name="Forca">Soma dos pesos das arestas incidentes (publicações em coautoria, contadas por parceria).</param>
/// <param name="CentralidadeDeGrau">Grau dividido por (n - 1), entre 0 e 1.</param>
/// <param name="Proximidade">Proximidade normalizada (Wasserman-Faust), entre 0 e 1.</param>
/// <param name="Intermediacao">Intermediação normalizada por (n - 1)(n - 2) / 2, entre 0 e 1.</param>
public sealed record MetricasAutor(
    Autor Autor,
    int Grau,
    int Forca,
    double CentralidadeDeGrau,
    double Proximidade,
    double Intermediacao);

/// <summary>
/// Métricas de centralidade calculadas sobre o grafo não direcionado de coautoria.
/// Proximidade e intermediação consideram os caminhos sem peso (número de saltos),
/// ou seja, a distância entre dois autores é a quantidade mínima de coautorias
/// necessárias para ligar um ao outro.
/// </summary>
public static class Centralidade
{
    /// <summary>
    /// Proximidade (closeness) de cada autor, indexada pelo identificador do autor.
    /// <para>
    /// Em redes com várias componentes conexas, a definição clássica (1 / soma das distâncias)
    /// não funciona, pois existem distâncias infinitas. Usa-se a variante de Wasserman e Faust:
    /// C(v) = (r / (n - 1)) * (r / S), em que r é o número de autores alcançáveis a partir de v
    /// e S é a soma das distâncias até eles. Autores isolados recebem 0.
    /// </para>
    /// Custo: O(|V| * (|V| + |E|)), uma BFS por vértice.
    /// </summary>
    public static IReadOnlyDictionary<string, double> CalcularProximidade(RedeCoautoria rede)
    {
        var grafo = GrafoIndexado.Criar(rede);
        var n = grafo.Quantidade;
        var resultado = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        var distancias = new int[n];
        var ordem = new int[n];

        for (var origem = 0; origem < n; origem++)
        {
            var alcancados = grafo.BuscaEmLargura(origem, distancias, ordem) - 1;
            long somaDistancias = 0;
            for (var i = 1; i <= alcancados; i++)
                somaDistancias += distancias[ordem[i]];

            var proximidade = alcancados == 0 || n <= 1
                ? 0.0
                : (alcancados / (double)(n - 1)) * (alcancados / (double)somaDistancias);

            resultado[grafo.Autores[origem].Id] = proximidade;
        }

        return resultado;
    }

    /// <summary>
    /// Intermediação (betweenness) de cada autor, indexada pelo identificador do autor,
    /// pelo algoritmo de Brandes (2001).
    /// <para>
    /// A intermediação de v é a soma, sobre todos os pares de autores (s, t) diferentes de v,
    /// da fração dos caminhos mínimos entre s e t que passam por v. Autores com valor alto
    /// funcionam como "pontes" entre grupos. Como o grafo é não direcionado, cada par é contado
    /// uma única vez. Com <paramref name="normalizar"/> verdadeiro, o valor é dividido pelo
    /// máximo possível, (n - 1)(n - 2) / 2, e fica entre 0 e 1.
    /// </para>
    /// Custo: O(|V| * |E|) para grafos sem peso.
    /// </summary>
    public static IReadOnlyDictionary<string, double> CalcularIntermediacao(RedeCoautoria rede, bool normalizar = true)
    {
        var grafo = GrafoIndexado.Criar(rede);
        var n = grafo.Quantidade;

        var bruta = new double[n];
        var distancias = new int[n];
        var ordem = new int[n];
        var caminhos = new double[n]; // sigma: quantidade de caminhos mínimos da origem até cada vértice
        var dependencia = new double[n]; // delta

        for (var origem = 0; origem < n; origem++)
        {
            // Fase 1: BFS contando caminhos mínimos. O vetor "ordem" guarda os vértices
            // do mais próximo ao mais distante da origem (serve de fila e, depois, de pilha).
            var alcancados = grafo.BuscaEmLargura(origem, distancias, ordem);

            Array.Clear(caminhos, 0, n);
            Array.Clear(dependencia, 0, n);
            caminhos[origem] = 1;

            for (var i = 0; i < alcancados; i++)
            {
                var atual = ordem[i];
                foreach (var vizinho in grafo.Adjacencia[atual])
                {
                    if (distancias[vizinho] == distancias[atual] + 1)
                        caminhos[vizinho] += caminhos[atual];
                }
            }

            // Fase 2: do mais distante para o mais próximo, acumula a dependência
            // de cada vértice sobre seus predecessores nos caminhos mínimos.
            for (var i = alcancados - 1; i >= 0; i--)
            {
                var w = ordem[i];
                foreach (var v in grafo.Adjacencia[w])
                {
                    if (distancias[v] == distancias[w] - 1)
                        dependencia[v] += caminhos[v] / caminhos[w] * (1.0 + dependencia[w]);
                }

                if (w != origem)
                    bruta[w] += dependencia[w];
            }
        }

        var resultado = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        // Cada par não ordenado {s, t} foi somado duas vezes (s -> t e t -> s).
        var divisor = normalizar && n > 2 ? (n - 1.0) * (n - 2.0) : 2.0;

        for (var i = 0; i < n; i++)
            resultado[grafo.Autores[i].Id] = bruta[i] / divisor;

        return resultado;
    }

    /// <summary>
    /// Ranking com todas as métricas. Ordena por intermediação, depois por grau,
    /// força, proximidade e nome, para que o resultado seja sempre reproduzível.
    /// </summary>
    public static IReadOnlyList<MetricasAutor> ObterRankingCompleto(RedeCoautoria rede)
    {
        var proximidade = CalcularProximidade(rede);
        var intermediacao = CalcularIntermediacao(rede);
        var n = rede.Autores.Count;

        return rede.Autores
            .Select(autor =>
            {
                var vizinhos = rede.ObterVizinhos(autor.Id);
                var grau = vizinhos.Count;
                var forca = vizinhos.Sum(item => item.Aresta.Peso);
                var centralidadeDeGrau = n <= 1 ? 0.0 : grau / (double)(n - 1);

                return new MetricasAutor(
                    autor,
                    grau,
                    forca,
                    centralidadeDeGrau,
                    proximidade[autor.Id],
                    intermediacao[autor.Id]);
            })
            .OrderByDescending(item => item.Intermediacao)
            .ThenByDescending(item => item.Grau)
            .ThenByDescending(item => item.Forca)
            .ThenByDescending(item => item.Proximidade)
            .ThenBy(item => item.Autor.Nome, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
