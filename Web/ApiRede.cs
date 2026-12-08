using AnaliseRedesColaboracao.Algorithms;
using AnaliseRedesColaboracao.Data;
using AnaliseRedesColaboracao.Domain;
using AnaliseRedesColaboracao.Graph;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace AnaliseRedesColaboracao.Web
{
    public sealed record AutorDto(
        string Id,
        string Nome,
        int Grau,
        int Forca,
        double CentralidadeDeGrau,
        double Proximidade,
        double Intermediacao,
        int Comunidade,
        int Componente);

    public sealed record ArestaDto(
        string A,
        string B,
        int Peso,
        IReadOnlyDictionary<int, int> PorAno,
        IReadOnlyDictionary<string, int> PorArea);

    public sealed record ResumoDto(
        int Autores,
        int Publicacoes,
        int Relacoes,
        int Componentes,
        int MaiorComponente,
        int Isolados,
        double Densidade,
        int Comunidades,
        int? Diametro,
        double? DistanciaMedia);

    public sealed record EvolucaoDto(int Ano, int Autores, int Publicacoes, int Relacoes);

    public sealed record AreaDto(string Area, int Publicacoes, int Autores);

    public sealed record RedeDto(
        int? AnoMin,
        int? AnoMax,
        int? De,
        int? Ate,
        ResumoDto Resumo,
        IReadOnlyList<AutorDto> Autores,
        IReadOnlyList<ArestaDto> Arestas,
        IReadOnlyList<EvolucaoDto> Evolucao,
        IReadOnlyList<AreaDto> Areas,
        IReadOnlyList<ResultadoConexaoAreas> Conexoes,
        FonteDados? Fonte = null);

    public sealed record AutorRefDto(string Id, string Nome);

    public sealed record CaminhoDto(int? Distancia, IReadOnlyList<AutorRefDto> Caminho);

    /// <summary>
    /// Converte os resultados dos algoritmos em objetos simples, prontos para virar JSON.
    /// Fica separada do servidor HTTP para poder ser testada sem abrir porta nenhuma.
    /// </summary>
    /// 
    public static class ApiRede
    {
        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        {
            WriteIndented = false,
            // Mantém os acentos legíveis no JSON; o conteúdo só é inserido na página como texto.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        /// <summary>
        /// Monta a rede do período [de, ate] (qualquer limite pode ser nulo) com todas as métricas.
        /// A evolução anual e os anos mínimo/máximo sempre cobrem a rede inteira, para o gráfico
        /// e o controle de período não mudarem de escala quando o recorte muda.
        /// </summary>
        public static RedeDto MontarRede(RedeCoautoria rede, int? de, int? ate, FonteDados? fonte = null)
        {
            ArgumentNullException.ThrowIfNull(rede);

            var anos = rede.Publicacoes.Select(publicacao => publicacao.Ano).Distinct().Order().ToList();
            var visao = de.HasValue || ate.HasValue ? rede.CriarVisaoTemporal(de, ate) : rede;

            var analise = Centralidade.AnalisarCompleto(visao); // proximidade, intermediação e distâncias em uma passada
            var ranking = analise.Ranking;
            var comunidades = AnaliseRede.DetectarComunidadesPorPropagacaoDeRotulos(visao);
            var componentes = AnaliseRede.ObterComponentesConexas(visao);
            var estrutura = BuscasRede.ObterResumoEstrutural(visao);
            var distancias = analise.Distancias;

            var comunidadePorAutor = IndexarPorGrupo(comunidades);
            var componentePorAutor = IndexarPorGrupo(componentes);

            var autores = ranking
                .Select(item => new AutorDto(
                    item.Autor.Id,
                    item.Autor.Nome,
                    item.Grau,
                    item.Forca,
                    item.CentralidadeDeGrau,
                    item.Proximidade,
                    item.Intermediacao,
                    comunidadePorAutor[item.Autor.Id],
                    componentePorAutor[item.Autor.Id]))
                .ToList();

            var arestas = visao.Arestas
                .OrderBy(aresta => aresta.AutorAId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(aresta => aresta.AutorBId, StringComparer.OrdinalIgnoreCase)
                .Select(aresta => new ArestaDto(
                    aresta.AutorAId,
                    aresta.AutorBId,
                    aresta.Peso,
                    aresta.PublicacoesPorAno.ToDictionary(item => item.Key, item => item.Value),
                    aresta.PublicacoesPorArea.ToDictionary(item => item.Key, item => item.Value)))
                .ToList();

            var resumo = new ResumoDto(
                visao.Autores.Count,
                visao.Publicacoes.Count,
                visao.Arestas.Count,
                estrutura.QuantidadeComponentes,
                estrutura.TamanhoMaiorComponente,
                estrutura.AutoresIsolados,
                estrutura.Densidade,
                comunidades.Count,
                distancias?.Diametro,
                distancias?.DistanciaMedia);

            var evolucao = anos
                .Select(ano =>
                {
                    var recorte = rede.CriarVisaoTemporal(ano, ano);
                    return new EvolucaoDto(ano, recorte.Autores.Count, recorte.Publicacoes.Count, recorte.Arestas.Count);
                })
                .ToList();

            var areas = visao.Publicacoes
                .GroupBy(publicacao => publicacao.Area, StringComparer.OrdinalIgnoreCase)
                .Select(grupo => new AreaDto(
                    grupo.First().Area,
                    grupo.Count(),
                    grupo.SelectMany(publicacao => publicacao.AutoresIds).Distinct(StringComparer.OrdinalIgnoreCase).Count()))
                .OrderByDescending(area => area.Publicacoes)
                .ThenBy(area => area.Area, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return new RedeDto(
                anos.Count == 0 ? null : anos[0],
                anos.Count == 0 ? null : anos[^1],
                de,
                ate,
                resumo,
                autores,
                arestas,
                evolucao,
                areas,
                AnaliseRede.ObterConexoesEntreAreas(visao),
                fonte);
        }

        /// <summary>
        /// Caminho mínimo entre dois autores dentro do período. Lança ArgumentException
        /// se algum dos autores não existir na rede daquele período.
        /// </summary>
        public static CaminhoDto MontarCaminho(RedeCoautoria rede, string origemId, string destinoId, int? de, int? ate)
        {
            ArgumentNullException.ThrowIfNull(rede);

            var visao = de.HasValue || ate.HasValue ? rede.CriarVisaoTemporal(de, ate) : rede;
            var caminho = BuscasRede.ObterCaminhoMinimo(visao, origemId, destinoId);

            return caminho is null
                ? new CaminhoDto(null, [])
                : new CaminhoDto(caminho.Count - 1, caminho.Select(autor => new AutorRefDto(autor.Id, autor.Nome)).ToList());
        }

        /// <summary>
        /// Cadastra uma publicação. Valida tudo antes de criar autores novos, para uma entrada
        /// inválida não deixar autores soltos na rede. Retorna a quantidade de autores da publicação.
        /// </summary>
        public static int CadastrarPublicacao(RedeCoautoria rede, string? titulo, int ano, string? area, IEnumerable<string>? nomes)
        {
            ArgumentNullException.ThrowIfNull(rede);

            var nomesLimpos = (nomes ?? [])
                .Where(nome => !string.IsNullOrWhiteSpace(nome))
                .Select(nome => nome.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (nomesLimpos.Count == 0)
                throw new ArgumentException("Informe pelo menos um autor.");

            // O construtor de Publicacao já tem todas as regras de validação (título, ano, área).
            _ = new Publicacao("VALIDACAO", titulo ?? "", ano, area ?? "", ["x"]);

            var ids = nomesLimpos.Select(rede.ObterOuCriarAutor).Select(autor => autor.Id).ToList();
            rede.AdicionarPublicacao(titulo!, ano, area!, ids);
            return ids.Count;
        }

        private static Dictionary<string, int> IndexarPorGrupo(IReadOnlyList<IReadOnlyList<Autor>> grupos)
        {
            var resultado = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < grupos.Count; i++)
            {
                foreach (var autor in grupos[i])
                    resultado[autor.Id] = i;
            }

            return resultado;
        }
    }
}
