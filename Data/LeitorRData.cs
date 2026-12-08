using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace AnaliseRedesColaboracao.Data;

/// <summary>
/// Um objeto R lido de um arquivo .RData: o conteúdo e seus atributos (names, levels, class...).
/// <see cref="Valor"/> é <c>int[]</c> (inteiros, lógicos e fatores), <c>double[]</c>, <c>string?[]</c> (texto; null = NA)
/// ou <c>ObjetoR[]</c> (listas, incluindo data.frames).
/// </summary>
public sealed class ObjetoR
{
    public object? Valor { get; init; }
    public Dictionary<string, ObjetoR> Atributos { get; } = [];

    /// <summary>Valor que o R usa para NA em vetores de inteiros e fatores.</summary>
    public const int InteiroNA = int.MinValue;

    public int[] Inteiros => Valor as int[] ?? throw new InvalidDataException("O objeto R não é um vetor de inteiros.");
    public double[] Reais => Valor as double[] ?? throw new InvalidDataException("O objeto R não é um vetor numérico.");

    /// <summary>Vetor de texto; um fator é convertido usando seus "levels".</summary>
    public string?[] Textos
    {
        get
        {
            if (Valor is string?[] textos)
                return textos;
            if (Valor is int[] codigos && Atributos.TryGetValue("levels", out var niveis) && niveis.Valor is string?[] rotulos)
                return codigos.Select(c => c == InteiroNA ? null : rotulos[c - 1]).ToArray();
            throw new InvalidDataException("O objeto R não é um vetor de texto nem um fator.");
        }
    }

    /// <summary>Colunas de um data.frame (ou elementos de uma lista nomeada), pelo nome.</summary>
    public IReadOnlyDictionary<string, ObjetoR> Colunas
    {
        get
        {
            if (Valor is not ObjetoR[] itens || !Atributos.TryGetValue("names", out var nomes) || nomes.Valor is not string?[] chaves)
                throw new InvalidDataException("O objeto R não é uma lista nomeada.");
            var resultado = new Dictionary<string, ObjetoR>();
            for (var i = 0; i < itens.Length; i++)
                resultado[chaves[i] ?? ""] = itens[i];
            return resultado;
        }
    }
}

/// <summary>
/// Leitor mínimo de arquivos .RData (serialização XDR do R, versões 2 e 3, compactados com gzip).
/// Suporta o que aparece em data.frames comuns: vetores de inteiros, reais, lógicos e texto, fatores, listas,
/// pairlists e as formas compactas (ALTREP) de sequências e de texto adiado. Não suporta ambientes,
/// funções e outros objetos arbitrários: nesses casos lança <see cref="InvalidDataException"/>.
/// </summary>
public static class LeitorRData
{
    private const int Nulo = 254, AmbienteGlobal = 253, ValorNaoLigado = 252, ArgumentoAusente = 251,
        EspacoDeNomesBase = 250, ReferenciaPersistida = 247, AmbienteVazio = 242, AmbienteBase = 241,
        Referencia = 255, Altrep = 238, ListaComAtributos = 239, LinguagemComAtributos = 240;

    /// <summary>Lê um arquivo .RData e devolve os objetos salvos nele, pelo nome.</summary>
    public static Dictionary<string, ObjetoR> LerArquivo(string caminho)
    {
        using var arquivo = File.OpenRead(caminho);
        return Ler(arquivo);
    }

    public static Dictionary<string, ObjetoR> Ler(Stream fluxo)
    {
        using var descompactado = new GZipStream(fluxo, CompressionMode.Decompress);
        using var memoria = new MemoryStream();
        descompactado.CopyTo(memoria);
        return new Leitor(memoria.GetBuffer().AsMemory(0, (int)memoria.Length)).LerSessao();
    }

    private sealed class Leitor(ReadOnlyMemory<byte> dados)
    {
        private readonly ReadOnlyMemory<byte> _dados = dados;
        private int _posicao;
        private readonly List<object?> _referencias = [];

        public Dictionary<string, ObjetoR> LerSessao()
        {
            var cabecalho = Encoding.ASCII.GetString(_dados.Span[..5]);
            if (cabecalho != "RDX3\n" && cabecalho != "RDX2\n")
                throw new InvalidDataException("O arquivo não é um .RData serializado pelo R (cabeçalho RDX2/RDX3 ausente).");
            _posicao = 5;
            if (Encoding.ASCII.GetString(_dados.Span.Slice(_posicao, 2)) != "X\n")
                throw new InvalidDataException("Só o formato binário XDR do R é suportado.");
            _posicao += 2;

            var versao = LerInteiro();
            LerInteiro(); // versão do R que gravou
            LerInteiro(); // versão mínima do R para ler
            if (versao == 3)
            {
                var tamanhoDoNome = LerInteiro(); // nome da codificação nativa
                _posicao += tamanhoDoNome;
            }

            var resultado = new Dictionary<string, ObjetoR>();
            var item = LerItem();
            if (item is not ListaR lista)
                throw new InvalidDataException("O arquivo .RData não contém uma lista de objetos salvos.");
            foreach (var (nome, valor) in lista.Itens)
                if (nome is not null && valor is ObjetoR objeto)
                    resultado[nome] = objeto;
            return resultado;
        }

        // Pairlist lida do arquivo: sequência de (tag, valor).
        private sealed record ListaR(List<(string? Nome, object? Valor)> Itens);

        private sealed record Simbolo(string Nome);

        private int LerInteiro()
        {
            var valor = BinaryPrimitives.ReadInt32BigEndian(_dados.Span.Slice(_posicao, 4));
            _posicao += 4;
            return valor;
        }

        private double LerReal()
        {
            var valor = BinaryPrimitives.ReadDoubleBigEndian(_dados.Span.Slice(_posicao, 8));
            _posicao += 8;
            return valor;
        }

        private int LerTamanho()
        {
            var tamanho = LerInteiro();
            if (tamanho == -1) // tamanho longo: dois inteiros de 32 bits
            {
                var alto = LerInteiro();
                var baixo = LerInteiro();
                var longo = ((long)alto << 32) | (uint)baixo;
                if (longo > int.MaxValue)
                    throw new InvalidDataException("Vetor R grande demais.");
                return (int)longo;
            }

            return tamanho;
        }

        private object? LerItem() => LerItemComMarcas(LerInteiro());

        private object? LerItemComMarcas(int marcas)
        {
            var tipo = marcas & 0xFF;
            var temAtributos = (marcas & 0x200) != 0;
            var temTag = (marcas & 0x400) != 0;

            switch (tipo)
            {
                case Nulo:
                case AmbienteGlobal:
                case ValorNaoLigado:
                case ArgumentoAusente:
                case EspacoDeNomesBase:
                case AmbienteVazio:
                case AmbienteBase:
                    return null;

                case Referencia:
                {
                    var indice = marcas >> 8;
                    if (indice == 0)
                        indice = LerInteiro();
                    return _referencias[indice - 1];
                }

                case ReferenciaPersistida:
                    throw new InvalidDataException("Referências persistidas do R não são suportadas.");

                case 1: // símbolo
                {
                    var nome = (string?)LerItem() ?? "";
                    var simbolo = new Simbolo(nome);
                    _referencias.Add(simbolo);
                    return simbolo;
                }

                case 2: // pairlist
                case 6: // chamada (language)
                case ListaComAtributos:
                case LinguagemComAtributos:
                    return LerPairlist(marcas);

                case 9: // CHARSXP
                {
                    var tamanho = LerInteiro();
                    if (tamanho == -1)
                        return null;
                    var bytes = _dados.Span.Slice(_posicao, tamanho);
                    _posicao += tamanho;
                    var latin1 = ((marcas >> 12) & 4) != 0;
                    return (latin1 ? Encoding.Latin1 : Encoding.UTF8).GetString(bytes);
                }

                case 10: // lógico
                case 13: // inteiro (e fatores)
                {
                    var valores = new int[LerTamanho()];
                    for (var i = 0; i < valores.Length; i++)
                        valores[i] = LerInteiro();
                    return ComAtributos(valores, temAtributos);
                }

                case 14: // real
                {
                    var valores = new double[LerTamanho()];
                    for (var i = 0; i < valores.Length; i++)
                        valores[i] = LerReal();
                    return ComAtributos(valores, temAtributos);
                }

                case 16: // texto
                {
                    var valores = new string?[LerTamanho()];
                    for (var i = 0; i < valores.Length; i++)
                    {
                        LerInteiro(); // marcas do CHARSXP
                        _posicao -= 4;
                        valores[i] = (string?)LerItem();
                    }

                    return ComAtributos(valores, temAtributos);
                }

                case 19: // lista (VECSXP, base dos data.frames)
                case 20: // expressão
                {
                    var itens = new ObjetoR[LerTamanho()];
                    for (var i = 0; i < itens.Length; i++)
                        itens[i] = Embrulhar(LerItem());
                    return ComAtributos(itens, temAtributos);
                }

                case Altrep:
                    return LerAltrep();

                default:
                    throw new InvalidDataException($"Tipo de objeto R não suportado (código {tipo}).");
            }
        }

        private ObjetoR ComAtributos(object valor, bool temAtributos)
        {
            var objeto = new ObjetoR { Valor = valor };
            if (temAtributos)
                PreencherAtributos(objeto, LerItem());
            return objeto;
        }

        private static ObjetoR Embrulhar(object? item) =>
            item as ObjetoR ?? new ObjetoR { Valor = item };

        private static void PreencherAtributos(ObjetoR objeto, object? atributos)
        {
            if (atributos is not ListaR lista)
                return;
            foreach (var (nome, valor) in lista.Itens)
                if (nome is not null && valor is ObjetoR atributo)
                    objeto.Atributos[nome] = atributo;
        }

        private ListaR LerPairlist(int marcasDoPrimeiro)
        {
            var itens = new List<(string?, object?)>();
            var marcas = marcasDoPrimeiro;
            while (true)
            {
                var tipo = marcas & 0xFF;
                if (tipo is not (2 or 6 or ListaComAtributos or LinguagemComAtributos))
                    break;
                if ((marcas & 0x200) != 0)
                    LerItem(); // atributos do nó: não usados
                string? nome = null;
                if ((marcas & 0x400) != 0)
                    nome = (LerItem() as Simbolo)?.Nome;
                itens.Add((nome, LerItem()));
                marcas = LerInteiro();
                if ((marcas & 0xFF) == Nulo)
                    return new ListaR(itens);
            }

            // Cauda que não é lista (par "pontilhado"); aparece no estado de textos adiados (ALTREP).
            itens.Add((null, LerItemComMarcas(marcas)));
            return new ListaR(itens);
        }

        // O estado de vetores "wrap" é uma lista (ou pairlist) cujo primeiro elemento é o vetor embrulhado.
        private static ObjetoR? PrimeiroElemento(object? estado) => estado switch
        {
            ObjetoR { Valor: ObjetoR[] { Length: > 0 } itens } => itens[0],
            ListaR { Itens.Count: > 0 } lista => lista.Itens[0].Valor as ObjetoR,
            _ => null,
        };

        private object? LerAltrep()
        {
            var informacao = LerItem() as ListaR;
            var estado = LerItem();
            var atributos = LerItem();
            var classe = (informacao?.Itens[0].Valor as Simbolo)?.Nome;

            ObjetoR resultado;
            switch (classe)
            {
                case "compact_intseq" when estado is ObjetoR { Valor: double[] s }:
                {
                    var valores = new int[(int)s[0]];
                    for (var i = 0; i < valores.Length; i++)
                        valores[i] = (int)(s[1] + i * s[2]);
                    resultado = new ObjetoR { Valor = valores };
                    break;
                }

                case "compact_realseq" when estado is ObjetoR { Valor: double[] s }:
                {
                    var valores = new double[(int)s[0]];
                    for (var i = 0; i < valores.Length; i++)
                        valores[i] = s[1] + i * s[2];
                    resultado = new ObjetoR { Valor = valores };
                    break;
                }

                case "deferred_string" when estado is ListaR { Itens.Count: > 0 } lista && lista.Itens[0].Valor is ObjetoR origem:
                {
                    var textos = origem.Valor switch
                    {
                        int[] inteiros => inteiros.Select(v => v == ObjetoR.InteiroNA ? null : v.ToString()).ToArray(),
                        double[] reais => reais.Select(v => double.IsNaN(v) ? null : v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)).ToArray(),
                        _ => throw new InvalidDataException("Texto adiado do R em formato inesperado."),
                    };
                    resultado = new ObjetoR { Valor = textos };
                    break;
                }

                case "wrap_integer" or "wrap_real" or "wrap_string" or "wrap_logical" or "wrap_complex" or "wrap_raw"
                    when PrimeiroElemento(estado) is { } conteudo:
                    resultado = conteudo;
                    break;

                default:
                    throw new InvalidDataException($"Vetor compacto do R não suportado ({classe ?? "desconhecido"}).");
            }

            PreencherAtributos(resultado, atributos);
            return resultado;
        }
    }
}
