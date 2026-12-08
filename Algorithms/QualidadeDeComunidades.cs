using AnaliseRedesColaboracao.Domain;
using AnaliseRedesColaboracao.Graph;

namespace AnaliseRedesColaboracao.Algorithms;

/// <summary>Medidas para avaliar uma partição da rede em comunidades.</summary>
public static class QualidadeDeComunidades
{
    /// <summary>
    /// Modularidade de Newman (com pesos): Q = soma, sobre as comunidades c, de
    /// [ peso das arestas dentro de c / W - (força total de c / 2W)^2 ], com W = peso total das arestas.
    /// Vale no máximo 1; perto de 0 significa que a partição não é melhor do que uma divisão ao acaso,
    /// e valores acima de uns 0,3 costumam indicar estrutura de comunidades. Autores fora de qualquer
    /// comunidade da lista são ignorados.
    /// </summary>
    public static double Modularidade(RedeCoautoria rede, IReadOnlyList<IReadOnlyList<Autor>> comunidades)
    {
        ArgumentNullException.ThrowIfNull(rede);
        ArgumentNullException.ThrowIfNull(comunidades);

        var comunidadeDoAutor = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var c = 0; c < comunidades.Count; c++)
            foreach (var autor in comunidades[c])
                comunidadeDoAutor[autor.Id] = c;

        var pesoTotal = 0.0;
        var pesoInterno = new double[comunidades.Count];
        var forca = new double[comunidades.Count];
        foreach (var aresta in rede.Arestas)
        {
            double peso = aresta.Peso;
            pesoTotal += peso;
            var temA = comunidadeDoAutor.TryGetValue(aresta.AutorAId, out var a);
            var temB = comunidadeDoAutor.TryGetValue(aresta.AutorBId, out var b);
            if (temA)
                forca[a] += peso;
            if (temB)
                forca[b] += peso;
            if (temA && temB && a == b)
                pesoInterno[a] += peso;
        }

        if (pesoTotal == 0)
            return 0;

        var q = 0.0;
        for (var c = 0; c < comunidades.Count; c++)
            q += pesoInterno[c] / pesoTotal - Math.Pow(forca[c] / (2 * pesoTotal), 2);
        return q;
    }
}
