using AnaliseRedesColaboracao.ConsoleApp;
using AnaliseRedesColaboracao.Data;
using AnaliseRedesColaboracao.Web;

//var rede = DadosExemplo.CriarRede();

// Opcoes de linha de comando:
//   --web               abre direto a interface grafica no navegador (sem --web, abre o menu de console;
//   opcao 11, tambem abre interface grafica
//   --dados arquivo.csv usa outra base de publicacoes (formato descrito em dados/README.md)
//   --demo              usa os dados ficticios de demonstracao
//   --preparar-madstat <pasta "Full data"> <saida.csv> [--periodicos A B ...] [--ano-inicial N] [--ano-final N]
//                       converte a base MADStat (.RData) para o CSV usado pelo programa
// Sem --dados nem --demo, abre a base real versionada em dados/.

if (args.Contains("--preparar-madstat"))
    return PrepararMadStat(args);

BaseCarregada baseDeDados;
try
{
    baseDeDados = BaseDeDados.Carregar(args);
}
catch (Exception excecao) when (excecao is ArgumentException or IOException or InvalidDataException)
{
    Console.WriteLine($"Nao foi possivel carregar a base de dados: {excecao.Message}");
    return 1;
}

Console.WriteLine($"Base carregada: {baseDeDados.Fonte.Nome} " +
    $"({baseDeDados.Rede.Autores.Count} autores, {baseDeDados.Rede.Publicacoes.Count} publicacoes).");
if (baseDeDados.Aviso is not null)
    Console.WriteLine($"Aviso: {baseDeDados.Aviso}");

if (args.Contains("--experimentos"))
{
    var indice = Array.IndexOf(args, "--experimentos");
    var saida = indice + 1 < args.Length && !args[indice + 1].StartsWith("--") ? args[indice + 1] : "resultados-experimentos.md";
    AnaliseRedesColaboracao.Experimentos.ExperimentosDeDesempenho.Executar(baseDeDados.Rede, baseDeDados.Fonte, saida, Console.Out);
    return 0;
}

if (args.Contains("--web"))
{
    ServidorWeb.ExecutarInterativo(baseDeDados.Rede, baseDeDados.Fonte);
    return 0;
}

new MenuConsole(baseDeDados.Rede, baseDeDados.Fonte).Executar();
return 0;

static int PrepararMadStat(string[] args)
{
    var i = Array.IndexOf(args, "--preparar-madstat");
    if (i + 2 >= args.Length || args[i + 1].StartsWith("--") || args[i + 2].StartsWith("--"))
    {
        Console.WriteLine("Uso: dotnet run -- --preparar-madstat <pasta \"Full data\"> <saida.csv> [--periodicos A B ...] [--ano-inicial N] [--ano-final N]");
        return 1;
    }

    var periodicos = new List<string>();
    int anoInicial = 2001, anoFinal = 2015;
    for (var j = i + 3; j < args.Length; j++)
    {
        switch (args[j])
        {
            case "--periodicos":
                while (j + 1 < args.Length && !args[j + 1].StartsWith("--"))
                    periodicos.Add(args[++j]);
                break;
            case "--ano-inicial" when j + 1 < args.Length && int.TryParse(args[j + 1], out var inicial):
                anoInicial = inicial;
                j++;
                break;
            case "--ano-final" when j + 1 < args.Length && int.TryParse(args[j + 1], out var final):
                anoFinal = final;
                j++;
                break;
            default:
                Console.WriteLine($"Argumento nao reconhecido: {args[j]}");
                return 1;
        }
    }

    try
    {
        var resultado = PreparadorMadStat.Preparar(args[i + 1], args[i + 2],
            periodicos.Count > 0 ? periodicos : null, anoInicial, anoFinal);
        Console.WriteLine($"{resultado.Artigos} artigos, {resultado.Autores} autores " +
            $"({resultado.AutoresComNomeRepetido} com nome repetido, desambiguados pelo ID).");
        return 0;
    }
    catch (Exception excecao) when (excecao is ArgumentException or IOException or InvalidDataException or KeyNotFoundException)
    {
        Console.WriteLine($"Nao foi possivel preparar a base: {excecao.Message}");
        return 1;
    }

}