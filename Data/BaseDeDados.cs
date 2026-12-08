using AnaliseRedesColaboracao.Graph;

namespace AnaliseRedesColaboracao.Data;

/// <summary>A rede carregada, de onde ela veio e um aviso opcional para o usuário.</summary>
public sealed record BaseCarregada(RedeCoautoria Rede, FonteDados Fonte, string? Aviso);

/// <summary>
/// Escolhe qual base o programa abre, a partir dos argumentos de linha de comando:
/// <c>--Data caminho.csv</c> usa um arquivo CSV; <c>--demo</c> usa os dados fictícios de exemplo;
/// sem argumentos, usa a base real versionada em <c>Data/</c> e, se ela não for encontrada, os dados de exemplo.
/// </summary>
public static class BaseDeDados
{
    public const string ArquivoPadrao = "madstat_estatistica_2001_2015.csv";

    public static BaseCarregada Carregar(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Contains("--demo"))
            return CriarDemonstracao(aviso: null);

        var indice = Array.IndexOf(args, "--Data");
        if (indice >= 0)
        {
            if (indice + 1 >= args.Length)
                throw new ArgumentException("Use: --Data caminho/do/arquivo.csv");

            return ImportarComRelatorio(args[indice + 1]);
        }

        var padrao = LocalizarArquivoPadrao();
        return padrao is null
            ? CriarDemonstracao($"A base real ({ArquivoPadrao}) não foi encontrada; usando os dados fictícios de demonstração.")
            : ImportarComRelatorio(padrao);
    }

    private static BaseCarregada ImportarComRelatorio(string caminho)
    {
        var resultado = ImportadorCsv.ImportarArquivo(caminho);

        string? aviso = null;
        if (resultado.TotalDeProblemas > 0)
        {
            aviso = $"{resultado.TotalDeProblemas} registro(s) descartado(s) na importação. " +
                    string.Join(" ", resultado.Problemas.Take(3));
        }

        return new BaseCarregada(resultado.Rede, resultado.Fonte, aviso);
    }

    private static BaseCarregada CriarDemonstracao(string? aviso) =>
        new(
            DadosExemplo.CriarRede(),
            new FonteDados("Dados de demonstração (fictícios)", Recorte: "8 publicações inventadas, 2021 a 2025", RotuloArea: "Área"),
            aviso);

    /// <summary>
    /// Procura dados/&lt;arquivo&gt; ao lado do executável e, subindo as pastas, a partir da pasta atual
    /// (assim funciona tanto com "dotnet run" quanto no Visual Studio).
    /// </summary>
    private static string? LocalizarArquivoPadrao()
    {
        foreach (var inicio in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var pasta = new DirectoryInfo(inicio); pasta is not null; pasta = pasta.Parent)
            {
                var candidato = Path.Combine(pasta.FullName, "Data", ArquivoPadrao);
                if (File.Exists(candidato))
                    return candidato;
            }
        }

        return null;
    }
}
