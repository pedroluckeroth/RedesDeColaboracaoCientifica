using AnaliseRedesColaboracao.Graph;

namespace AnaliseRedesColaboracao.Tests
{
    /// <summary>
    /// Atalhos para montar redes pequenas, desenhadas à mão, cujos resultados
    /// podem ser calculados no papel.
    /// </summary>

    internal static class RedeDeTeste
    {
        /// <summary>Cada argumento é uma publicação (lista de nomes de autores). Ano 2020, área "Geral".</summary>
        public static RedeCoautoria CriarSimples(params string[][] publicacoes)
        {
            return CriarDetalhada(publicacoes
                .Select(autores => (2020, "Geral", autores))
                .ToArray());
        }

        public static RedeCoautoria CriarDetalhada(params (int Ano, string Area, string[] Autores)[] publicacoes)
        {
            var rede = new RedeCoautoria();

            for (var i = 0; i < publicacoes.Length; i++)
            {
                var (ano, area, nomes) = publicacoes[i];
                var ids = nomes
                    .Select(rede.ObterOuCriarAutor)
                    .Select(autor => autor.Id)
                    .ToList();

                rede.AdicionarPublicacao($"Publicacao {i + 1}", ano, area, ids);
            }

            return rede;
        }

        /// <summary>Identificador do autor com o nome informado.</summary>
        public static string Id(RedeCoautoria rede, string nome)
        {
            return rede.Autores.Single(autor => autor.Nome == nome).Id;
        }

        /// <summary>Cadeia A-B-C-D-E: cada par vizinho publicou uma vez.</summary>
        public static RedeCoautoria CriarCaminho(params string[] nomes)
        {
            var publicacoes = new List<string[]>();
            for (var i = 0; i + 1 < nomes.Length; i++)
                publicacoes.Add([nomes[i], nomes[i + 1]]);

            return CriarSimples(publicacoes.ToArray());
        }
    }
}
