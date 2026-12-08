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
/// Ranking completo de centralidade e estatísticas de distância da maior componente.
/// </summary>
/// <param name="Ranking">Autores com todas as métricas, do mais ao menos intermediário.</param>
/// <param name="Distancias">Diâmetro e distância média da maior componente; null se não houver nenhuma coautoria.</param>
public sealed record AnaliseDeCentralidade(
    IReadOnlyList<MetricasAutor> Ranking,
    EstatisticasDeDistancia? Distancias);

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
        var motor = MotorDeCaminhos.Executar(grafo, calcularIntermediacao: false);
        return ParaDicionario(grafo, motor.Proximidade);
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
        var motor = MotorDeCaminhos.Executar(grafo, calcularIntermediacao: true);
        return ParaDicionario(grafo, Normalizar(motor.IntermediacaoBruta, grafo.Quantidade, normalizar));
    }

    /// <summary>
    /// Ranking com todas as métricas. Ordena por intermediação, depois por grau,
    /// força, proximidade e nome, para que o resultado seja sempre reproduzível.
    /// </summary>
    public static IReadOnlyList<MetricasAutor> ObterRankingCompleto(RedeCoautoria rede) =>
        AnalisarCompleto(rede).Ranking;

    /// <summary>
    /// Calcula, em uma só passada de buscas em largura, o ranking completo e as estatísticas de distância
    /// (diâmetro e distância média da maior componente). É o jeito mais barato de obter tudo de uma vez.
    /// </summary>
    public static AnaliseDeCentralidade AnalisarCompleto(RedeCoautoria rede)
    {
        var grafo = GrafoIndexado.Criar(rede);
        var n = grafo.Quantidade;
        var motor = MotorDeCaminhos.Executar(grafo, calcularIntermediacao: true);
        var intermediacao = Normalizar(motor.IntermediacaoBruta, n, normalizar: true);

        var ranking = new List<MetricasAutor>(n);
        for (var i = 0; i < n; i++)
        {
            var autor = grafo.Autores[i];
            var vizinhos = rede.ObterVizinhos(autor.Id);
            var grau = vizinhos.Count;
            var forca = vizinhos.Sum(item => item.Aresta.Peso);
            var centralidadeDeGrau = n <= 1 ? 0.0 : grau / (double)(n - 1);
            ranking.Add(new MetricasAutor(autor, grau, forca, centralidadeDeGrau, motor.Proximidade[i], intermediacao[i]));
        }

        var ordenado = ranking
            .OrderByDescending(item => item.Intermediacao)
            .ThenByDescending(item => item.Grau)
            .ThenByDescending(item => item.Forca)
            .ThenByDescending(item => item.Proximidade)
            .ThenBy(item => item.Autor.Nome, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new AnaliseDeCentralidade(ordenado, MotorDeCaminhos.ExtrairEstatisticas(grafo, motor));
    }

    // Cada par não ordenado {s, t} foi somado duas vezes (s -> t e t -> s); o máximo possível é (n - 1)(n - 2) / 2.
    private static double[] Normalizar(double[] bruta, int n, bool normalizar)
    {
        var divisor = normalizar && n > 2 ? (n - 1.0) * (n - 2.0) : 2.0;
        var resultado = new double[bruta.Length];
        for (var i = 0; i < bruta.Length; i++)
            resultado[i] = bruta[i] / divisor;

        return resultado;
    }

    private static Dictionary<string, double> ParaDicionario(GrafoIndexado grafo, double[] valores)
    {
        var resultado = new Dictionary<string, double>(grafo.Quantidade, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < grafo.Quantidade; i++)
            resultado[grafo.Autores[i].Id] = valores[i];

        return resultado;
    }
}
