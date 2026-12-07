using AnaliseRedesColaboracao.Domain;
using AnaliseRedesColaboracao.Graph;

namespace AnaliseRedesColaboracao.Algorithms;

/// <summary>
/// Fotografia da rede em vetores de inteiros, usada pelos algoritmos que fazem
/// muitas buscas (proximidade, intermediação, diâmetro).
/// Os autores são numerados de 0 a n-1 (ordenados pelo identificador, para que o
/// resultado seja sempre o mesmo) e a lista de adjacência vira um int[][].
/// Isso evita consultar dicionários e alocar listas a cada vizinho visitado.
/// </summary>
internal sealed class GrafoIndexado
{
    private readonly Dictionary<string, int> _indicePorId;

    public Autor[] Autores { get; }
    public int[][] Adjacencia { get; }
    public int Quantidade => Autores.Length;

    private GrafoIndexado(Autor[] autores, int[][] adjacencia, Dictionary<string, int> indicePorId)
    {
        Autores = autores;
        Adjacencia = adjacencia;
        _indicePorId = indicePorId;
    }

    public static GrafoIndexado Criar(RedeCoautoria rede)
    {
        ArgumentNullException.ThrowIfNull(rede);

        var autores = rede.Autores
            .OrderBy(autor => autor.Id, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var indicePorId = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < autores.Length; i++)
            indicePorId[autores[i].Id] = i;

        var adjacencia = new int[autores.Length][];
        for (var i = 0; i < autores.Length; i++)
        {
            adjacencia[i] = rede.ObterVizinhos(autores[i].Id)
                .Select(item => indicePorId[item.Vizinho.Id])
                .OrderBy(indice => indice)
                .ToArray();
        }

        return new GrafoIndexado(autores, adjacencia, indicePorId);
    }

    public bool TentarObterIndice(string autorId, out int indice)
    {
        if (autorId is null)
        {
            indice = -1;
            return false;
        }

        return _indicePorId.TryGetValue(autorId, out indice);
    }

    /// <summary>
    /// Busca em largura (BFS) a partir de <paramref name="origem"/>.
    /// Preenche <paramref name="distancias"/> (-1 = inalcançável) e devolve, em
    /// <paramref name="ordem"/>, os vértices na ordem em que foram visitados.
    /// Retorna a quantidade de vértices alcançados (incluindo a origem).
    /// Custo: O(|V| + |E|).
    /// </summary>
    public int BuscaEmLargura(int origem, int[] distancias, int[] ordem)
    {
        Array.Fill(distancias, -1);

        var inicio = 0;
        var fim = 0;
        ordem[fim++] = origem;
        distancias[origem] = 0;

        while (inicio < fim)
        {
            var atual = ordem[inicio++];

            foreach (var vizinho in Adjacencia[atual])
            {
                if (distancias[vizinho] != -1)
                    continue;

                distancias[vizinho] = distancias[atual] + 1;
                ordem[fim++] = vizinho;
            }
        }

        return fim;
    }
}
