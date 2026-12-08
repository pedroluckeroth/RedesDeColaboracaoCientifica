using System.Globalization;
using System.Text;
using AnaliseRedesColaboracao.Graph;

namespace AnaliseRedesColaboracao.Data;

/// <summary>
/// Resultado de uma importação: a rede pronta e um relatório do que foi lido e do que foi descartado.
/// </summary>
/// <param name="Rede">Rede de coautoria construída.</param>
/// <param name="Fonte">Descrição da base, lida dos comentários do cabeçalho do arquivo.</param>
/// <param name="LinhasLidas">Registros de dados encontrados (sem contar cabeçalho e comentários).</param>
/// <param name="PublicacoesImportadas">Registros aceitos.</param>
/// <param name="TotalDeProblemas">Registros descartados por algum problema.</param>
/// <param name="Problemas">Os primeiros problemas encontrados, com o número da linha.</param>
public sealed record ResultadoImportacao(
    RedeCoautoria Rede,
    FonteDados Fonte,
    int LinhasLidas,
    int PublicacoesImportadas,
    int TotalDeProblemas,
    IReadOnlyList<string> Problemas);

/// <summary>
/// Lê publicações de um arquivo CSV (UTF-8, separado por vírgula, com aspas para campos com vírgula)
/// e monta a <see cref="RedeCoautoria"/>.
/// <para>
/// Formato: linhas iniciais começando com "#" são metadados ("# chave: valor": fonte, url, citacao,
/// recorte, rotulo_area, separador_autores); em seguida, um cabeçalho com as colunas
/// <c>titulo, ano, area, autores</c> (em qualquer ordem; colunas extras são ignoradas) e uma linha por
/// publicação. Os autores ficam em um único campo, separados por "|" (ou pelo separador indicado nos metadados).
/// </para>
/// Registros inválidos não interrompem a importação: são descartados e contados no relatório.
/// </summary>
public static class ImportadorCsv
{
    private const int MaximoDeProblemasListados = 20;

    public static ResultadoImportacao ImportarArquivo(string caminho)
    {
        if (string.IsNullOrWhiteSpace(caminho))
            throw new ArgumentException("Informe o caminho do arquivo CSV.", nameof(caminho));

        if (!File.Exists(caminho))
            throw new FileNotFoundException($"Arquivo de dados não encontrado: {caminho}", caminho);

        var conteudo = File.ReadAllText(caminho, Encoding.UTF8);
        return ImportarTexto(conteudo, Path.GetFileNameWithoutExtension(caminho));
    }

    public static ResultadoImportacao ImportarTexto(string conteudo, string nomePadraoDaBase = "Base importada")
    {
        ArgumentNullException.ThrowIfNull(conteudo);

        var (metadados, corpo, linhaInicialDoCorpo) = SepararMetadados(conteudo);
        var registros = LerRegistros(corpo, linhaInicialDoCorpo);

        if (registros.Count == 0)
            throw new InvalidDataException("O arquivo não tem cabeçalho. Esperado: titulo,ano,area,autores.");

        var colunas = MapearColunas(registros[0].Campos);
        var separador = metadados.TryGetValue("separador_autores", out var sep) && sep.Length > 0 ? sep[0] : '|';

        var rede = new RedeCoautoria();
        var idPorNome = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var problemas = new List<string>();
        var totalDeProblemas = 0;
        var lidas = 0;
        var importadas = 0;

        void Registrar(int linha, string mensagem)
        {
            totalDeProblemas++;
            if (problemas.Count < MaximoDeProblemasListados)
                problemas.Add($"Linha {linha}: {mensagem}");
        }

        foreach (var registro in registros.Skip(1))
        {
            lidas++;
            var campos = registro.Campos;

            string Campo(int indice) => indice < campos.Count ? campos[indice].Trim() : "";

            var titulo = Campo(colunas.Titulo);
            var area = Campo(colunas.Area);

            if (titulo.Length == 0) { Registrar(registro.Linha, "título vazio."); continue; }
            if (area.Length == 0) { Registrar(registro.Linha, "área vazia."); continue; }
            if (!int.TryParse(Campo(colunas.Ano), NumberStyles.Integer, CultureInfo.InvariantCulture, out var ano) || ano < 1900)
            {
                Registrar(registro.Linha, $"ano inválido ('{Campo(colunas.Ano)}').");
                continue;
            }

            var nomes = Campo(colunas.Autores)
                .Split(separador)
                .Select(nome => nome.Trim())
                .Where(nome => nome.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (nomes.Count == 0) { Registrar(registro.Linha, "nenhum autor informado."); continue; }

            var ids = new List<string>(nomes.Count);
            foreach (var nome in nomes)
            {
                // O cache evita procurar o autor na rede a cada citação: ObterOuCriarAutor percorre todos os autores.
                if (!idPorNome.TryGetValue(nome, out var id))
                {
                    id = rede.ObterOuCriarAutor(nome).Id;
                    idPorNome[nome] = id;
                }

                ids.Add(id);
            }

            rede.AdicionarPublicacao(titulo, ano, area, ids);
            importadas++;
        }

        var fonte = new FonteDados(
            metadados.GetValueOrDefault("fonte", nomePadraoDaBase),
            metadados.GetValueOrDefault("url"),
            metadados.GetValueOrDefault("citacao"),
            metadados.GetValueOrDefault("recorte"),
            metadados.GetValueOrDefault("rotulo_area", "Área"));

        return new ResultadoImportacao(rede, fonte, lidas, importadas, totalDeProblemas, problemas);
    }

    // ---------- Metadados ----------

    private static (Dictionary<string, string> Metadados, string Corpo, int LinhaInicial) SepararMetadados(string conteudo)
    {
        var metadados = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var texto = conteudo.TrimStart('﻿'); // BOM de arquivos salvos pelo Excel/Bloco de Notas
        var posicao = 0;
        var linha = 1;

        while (posicao < texto.Length && texto[posicao] == '#')
        {
            var fim = texto.IndexOf('\n', posicao);
            var linhaTexto = (fim < 0 ? texto[posicao..] : texto[posicao..fim]).TrimEnd('\r');
            posicao = fim < 0 ? texto.Length : fim + 1;
            linha++;

            var separador = linhaTexto.IndexOf(':');
            if (separador > 1)
            {
                var chave = linhaTexto[1..separador].Trim();
                var valor = linhaTexto[(separador + 1)..].Trim();
                if (chave.Length > 0)
                    metadados[chave] = valor;
            }
        }

        return (metadados, texto[posicao..], linha);
    }

    // ---------- Colunas ----------

    private sealed record Colunas(int Titulo, int Ano, int Area, int Autores);

    private static Colunas MapearColunas(IReadOnlyList<string> cabecalho)
    {
        int Procurar(string nome)
        {
            for (var i = 0; i < cabecalho.Count; i++)
            {
                if (string.Equals(RemoverAcentos(cabecalho[i]).Trim(), nome, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        var titulo = Procurar("titulo");
        var ano = Procurar("ano");
        var area = Procurar("area");
        var autores = Procurar("autores");

        var faltando = new List<string>();
        if (titulo < 0) faltando.Add("titulo");
        if (ano < 0) faltando.Add("ano");
        if (area < 0) faltando.Add("area");
        if (autores < 0) faltando.Add("autores");

        if (faltando.Count > 0)
            throw new InvalidDataException($"Colunas obrigatórias ausentes no cabeçalho: {string.Join(", ", faltando)}. Esperado: titulo,ano,area,autores.");

        return new Colunas(titulo, ano, area, autores);
    }

    private static string RemoverAcentos(string texto)
    {
        var decomposto = texto.Normalize(NormalizationForm.FormD);
        var resultado = new StringBuilder(decomposto.Length);
        foreach (var c in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                resultado.Append(c);
        }

        return resultado.ToString();
    }

    // ---------- Leitor de CSV (RFC 4180) ----------

    private sealed record Registro(int Linha, List<string> Campos);

    /// <summary>
    /// Separa o texto em registros e campos. Campos entre aspas podem conter vírgulas, quebras de linha
    /// e aspas duplicadas (""). Linhas totalmente vazias são ignoradas.
    /// </summary>
    private static List<Registro> LerRegistros(string texto, int linhaInicial)
    {
        var registros = new List<Registro>();
        var campos = new List<string>();
        var campo = new StringBuilder();
        var entreAspas = false;
        var campoTeveAspas = false;
        var linhaAtual = linhaInicial;
        var linhaDoRegistro = linhaInicial;

        void FecharCampo()
        {
            campos.Add(campo.ToString());
            campo.Clear();
            campoTeveAspas = false;
        }

        void FecharRegistro()
        {
            FecharCampo();
            var vazio = campos.Count == 1 && campos[0].Length == 0 && !campoTeveAspas;
            if (!vazio)
                registros.Add(new Registro(linhaDoRegistro, campos));

            campos = [];
        }

        for (var i = 0; i < texto.Length; i++)
        {
            var c = texto[i];

            if (entreAspas)
            {
                if (c == '"')
                {
                    if (i + 1 < texto.Length && texto[i + 1] == '"') { campo.Append('"'); i++; }
                    else entreAspas = false;
                }
                else
                {
                    if (c == '\n') linhaAtual++;
                    campo.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '"' when campo.Length == 0:
                    entreAspas = true;
                    campoTeveAspas = true;
                    break;
                case ',':
                    FecharCampo();
                    break;
                case '\r':
                    break;
                case '\n':
                    FecharRegistro();
                    linhaAtual++;
                    linhaDoRegistro = linhaAtual;
                    break;
                default:
                    campo.Append(c);
                    break;
            }
        }

        if (entreAspas)
            throw new InvalidDataException($"Aspas não fechadas no registro que começa na linha {linhaDoRegistro}.");

        if (campo.Length > 0 || campos.Count > 0)
            FecharRegistro();

        return registros;
    }
}
