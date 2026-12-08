using System.Text;
using System.Text.RegularExpressions;

namespace AnaliseRedesColaboracao.Data;

/// <summary>Resultado da conversão da MADStat para CSV.</summary>
public sealed record ResultadoPreparo(int Artigos, int Autores, int AutoresComNomeRepetido);

/// <summary>
/// Converte a base MADStat (https://github.com/ZhengTracyKe/MADStat, pasta "Ready-to-use data matrice/Full data")
/// no CSV lido por <see cref="ImportadorCsv"/>, aplicando um recorte de periódicos e anos.
/// Substitui o antigo script em Python: o .RData é lido por <see cref="LeitorRData"/>.
/// </summary>
public static class PreparadorMadStat
{
    public static readonly string[] PeriodicosPadrao = ["AoS", "JASA", "Bka", "JRSSB", "Bcs", "AoAS"];

    public static ResultadoPreparo Preparar(string pastaDados, string arquivoSaida,
        IReadOnlyList<string>? periodicos = null, int anoInicial = 2001, int anoFinal = 2015)
    {
        periodicos ??= PeriodicosPadrao;
        if (anoInicial > anoFinal)
            throw new ArgumentException("O ano inicial não pode ser maior que o final.");

        var ligacoes = LeitorRData.LerArquivo(Path.Combine(pastaDados, "AuthorPaperInfo.RData"))["AuPapMat"].Colunas;
        var bibtex = LeitorRData.LerArquivo(Path.Combine(pastaDados, "BibtexInfo.RData"));
        var tabelaPeriodicos = bibtex["journal"].Colunas;
        var titulos = bibtex["paper"].Colunas["title"].Textos;
        var nomes = File.ReadLines(Path.Combine(pastaDados, "author_name.txt"), Encoding.UTF8)
            .Select(linha => linha.TrimEnd('\r', '\n'))
            .Where(linha => linha.Length > 0)
            .ToArray();

        var nomeDoPeriodico = new Dictionary<string, string>();
        var siglas = tabelaPeriodicos["shortName"].Textos;
        var nomesCompletos = tabelaPeriodicos["fullName"].Textos;
        for (var i = 0; i < siglas.Length; i++)
            if (siglas[i] is not null)
                nomeDoPeriodico[siglas[i]!] = nomesCompletos[i] ?? siglas[i]!;
        var desconhecidos = periodicos.Where(p => !nomeDoPeriodico.ContainsKey(p)).ToList();
        if (desconhecidos.Count > 0)
            throw new ArgumentException($"Periódicos desconhecidos: {string.Join(", ", desconhecidos)}.");

        var idAutor = ligacoes["idxAu"].Inteiros;
        var idArtigo = ligacoes["idxPap"].Inteiros;
        var ano = ligacoes["year"].Reais;
        var periodico = ligacoes["journal"].Textos;
        var escolhidos = new HashSet<string>(periodicos);

        // Recorte: autores por artigo (ordenados, sem repetição), mais periódico e ano de cada artigo.
        var autoresPorArtigo = new SortedDictionary<int, SortedSet<int>>();
        var periodicoPorArtigo = new Dictionary<int, string>();
        var anoPorArtigo = new Dictionary<int, int>();
        var autoresDoRecorte = new SortedSet<int>();
        for (var i = 0; i < idAutor.Length; i++)
        {
            if (periodico[i] is null || !escolhidos.Contains(periodico[i]!) || !(ano[i] >= anoInicial && ano[i] <= anoFinal))
                continue;
            if (!autoresPorArtigo.TryGetValue(idArtigo[i], out var conjunto))
            {
                autoresPorArtigo[idArtigo[i]] = conjunto = [];
                periodicoPorArtigo[idArtigo[i]] = periodico[i]!;
                anoPorArtigo[idArtigo[i]] = (int)ano[i];
            }

            conjunto.Add(idAutor[i]);
            autoresDoRecorte.Add(idAutor[i]);
        }

        // A rede identifica autores pelo nome. Quando pessoas diferentes (IDs diferentes) têm o mesmo nome
        // (ignorando maiúsculas), o ID da MADStat é anexado ao nome para não fundi-las em um só vértice.
        var contagem = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in autoresDoRecorte)
            contagem[nomes[id - 1]] = contagem.GetValueOrDefault(nomes[id - 1]) + 1;
        string NomeDeExibicao(int id) => contagem[nomes[id - 1]] > 1 ? $"{nomes[id - 1].Trim()} (autor {id})" : nomes[id - 1].Trim();

        using (var saida = new StreamWriter(arquivoSaida, false, new UTF8Encoding(false)) { NewLine = "\n" })
        {
            saida.WriteLine("# fonte: MADStat - Multi-Attribute Dataset on Statisticians (Ji, Jin, Ke e Li)");
            saida.WriteLine("# url: https://github.com/ZhengTracyKe/MADStat");
            saida.WriteLine("# citacao: Ji, P., Jin, J., Ke, Z. T., Li, W. (2022). Co-citation and Co-authorship Networks of Statisticians. " +
                "Journal of Business & Economic Statistics, 40(2), 469-485. doi:10.1080/07350015.2021.1978469");
            saida.WriteLine($"# recorte: periodicos {string.Join(", ", periodicos)}; anos {anoInicial} a {anoFinal}");
            saida.WriteLine("# rotulo_area: Periódico");
            saida.WriteLine("# separador_autores: |");
            saida.WriteLine("titulo,ano,area,autores");
            foreach (var (artigo, autores) in autoresPorArtigo)
            {
                var titulo = Regex.Replace(titulos[artigo - 1] ?? "", @"\s+", " ").Trim();
                var nomesDosAutores = autores.Select(NomeDeExibicao).ToList();
                if (nomesDosAutores.Any(n => n.Contains('|')))
                    throw new InvalidDataException("Um nome de autor contém o separador '|'.");
                saida.WriteLine(string.Join(',', Campo(titulo), anoPorArtigo[artigo],
                    Campo(nomeDoPeriodico[periodicoPorArtigo[artigo]]), Campo(string.Join('|', nomesDosAutores))));
            }
        }

        var repetidos = autoresDoRecorte.Count(id => contagem[nomes[id - 1]] > 1);
        return new ResultadoPreparo(autoresPorArtigo.Count, autoresDoRecorte.Count, repetidos);
    }

    // CSV (RFC 4180): aspas só quando o campo tem vírgula, aspas ou quebra de linha.
    private static string Campo(string valor) =>
        valor.AsSpan().IndexOfAny(",\"\r\n") >= 0 ? $"\"{valor.Replace("\"", "\"\"")}\"" : valor;
}
