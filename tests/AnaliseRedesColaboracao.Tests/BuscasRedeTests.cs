using AnaliseRedesColaboracao.Algorithms;
using AnaliseRedesColaboracao.Data;
using AnaliseRedesColaboracao.Graph;
using Xunit;

namespace AnaliseRedesColaboracao.Tests
{
    public class BuscasRedeTests
    {
        private const int Precisao = 6;

        // ---------- Distâncias e caminhos mínimos ----------

        [Fact]
        public void CalcularDistancias_RetornaSaltosAPartirDaOrigem()
        {
            var rede = RedeDeTeste.CriarCaminho("A", "B", "C", "D", "E");

            var distancias = BuscasRede.CalcularDistancias(rede, RedeDeTeste.Id(rede, "B"));

            Assert.Equal(5, distancias.Count);
            Assert.Equal(0, distancias[RedeDeTeste.Id(rede, "B")]);
            Assert.Equal(1, distancias[RedeDeTeste.Id(rede, "A")]);
            Assert.Equal(1, distancias[RedeDeTeste.Id(rede, "C")]);
            Assert.Equal(2, distancias[RedeDeTeste.Id(rede, "D")]);
            Assert.Equal(3, distancias[RedeDeTeste.Id(rede, "E")]);
        }

        [Fact]
        public void CalcularDistancias_NaoIncluiAutoresDeOutraComponente()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["C", "D"]);

            var distancias = BuscasRede.CalcularDistancias(rede, RedeDeTeste.Id(rede, "A"));

            Assert.Equal(2, distancias.Count);
            Assert.False(distancias.ContainsKey(RedeDeTeste.Id(rede, "C")));
        }

        [Fact]
        public void CaminhoMinimo_EscolheOAtalhoQuandoExiste()
        {
            var rede = RedeDeTeste.CriarCaminho("A", "B", "C", "D", "E");
            // Publicação extra liga A diretamente a E.
            rede.AdicionarPublicacao("Atalho", 2021, "Geral",
                [RedeDeTeste.Id(rede, "A"), RedeDeTeste.Id(rede, "E")]);

            var caminho = BuscasRede.ObterCaminhoMinimo(rede, RedeDeTeste.Id(rede, "A"), RedeDeTeste.Id(rede, "E"));

            Assert.NotNull(caminho);
            Assert.Equal(["A", "E"], caminho.Select(autor => autor.Nome));
            Assert.Equal(1, BuscasRede.ObterDistancia(rede, RedeDeTeste.Id(rede, "A"), RedeDeTeste.Id(rede, "E")));
        }

        [Fact]
        public void CaminhoMinimo_ComVariosCaminhosDeMesmoTamanhoEscolheSempreOMesmo()
        {
            // A-B-C-D-A: de A até C existem A-B-C e A-D-C.
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["B", "C"], ["C", "D"], ["D", "A"]);
            var a = RedeDeTeste.Id(rede, "A");
            var c = RedeDeTeste.Id(rede, "C");

            var primeiro = BuscasRede.ObterCaminhoMinimo(rede, a, c)!;
            var segundo = BuscasRede.ObterCaminhoMinimo(rede, a, c)!;

            Assert.Equal(3, primeiro.Count);
            Assert.Equal(["A", "B", "C"], primeiro.Select(autor => autor.Nome)); // vizinhos em ordem de id
            Assert.Equal(primeiro.Select(autor => autor.Id), segundo.Select(autor => autor.Id));
        }

        [Fact]
        public void CaminhoMinimo_EntreComponentesDiferentesRetornaNulo()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["C", "D"]);
            var a = RedeDeTeste.Id(rede, "A");
            var c = RedeDeTeste.Id(rede, "C");

            Assert.Null(BuscasRede.ObterCaminhoMinimo(rede, a, c));
            Assert.Null(BuscasRede.ObterDistancia(rede, a, c));
        }

        [Fact]
        public void CaminhoMinimo_ComOMesmoAutorRetornaSoEle()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"]);
            var a = RedeDeTeste.Id(rede, "A");

            var caminho = BuscasRede.ObterCaminhoMinimo(rede, a, a);

            Assert.NotNull(caminho);
            Assert.Single(caminho);
            Assert.Equal(0, BuscasRede.ObterDistancia(rede, a, a));
        }

        [Fact]
        public void Buscas_ComAutorInexistenteLancamArgumentException()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"]);
            var a = RedeDeTeste.Id(rede, "A");

            Assert.Throws<ArgumentException>(() => BuscasRede.CalcularDistancias(rede, "AUT999"));
            Assert.Throws<ArgumentException>(() => BuscasRede.ObterCaminhoMinimo(rede, a, "AUT999"));
            Assert.Throws<ArgumentException>(() => BuscasRede.ObterCaminhoMinimo(rede, "AUT999", a));
        }

        [Fact]
        public void DadosExemplo_CaminhoDeElisaAteAna()
        {
            var rede = DadosExemplo.CriarRede();

            var caminho = BuscasRede.ObterCaminhoMinimo(
                rede,
                RedeDeTeste.Id(rede, "Elisa Rocha"),
                RedeDeTeste.Id(rede, "Ana Martins"));

            Assert.NotNull(caminho);
            Assert.Equal(
                ["Elisa Rocha", "Gabriela Nunes", "Daniel Lima", "Ana Martins"],
                caminho.Select(autor => autor.Nome));
        }

        // ---------- Componentes conexas ----------

        [Fact]
        public void ComponentesConexas_SeparaGruposEOrdenaDoMaiorParaOMenor()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["B", "C"], ["D", "E"]);
            rede.ObterOuCriarAutor("F");

            var componentes = AnaliseRede.ObterComponentesConexas(rede);

            Assert.Equal([3, 2, 1], componentes.Select(componente => componente.Count));
        }

        [Fact]
        public void ComponentesConexas_UmaNovaPublicacaoPonteUneDuasComponentes()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["C", "D"]);
            Assert.Equal(2, AnaliseRede.ObterComponentesConexas(rede).Count);

            rede.AdicionarPublicacao("Ponte", 2021, "Geral",
                [RedeDeTeste.Id(rede, "B"), RedeDeTeste.Id(rede, "C")]);

            var componentes = AnaliseRede.ObterComponentesConexas(rede);
            Assert.Single(componentes);
            Assert.Equal(4, componentes[0].Count);
        }

        [Fact]
        public void ComponentesConexas_RedeVaziaNaoTemComponentes()
        {
            Assert.Empty(AnaliseRede.ObterComponentesConexas(new RedeCoautoria()));
        }

        [Fact]
        public void ComponentesConexas_CadaAutorApareceEmExatamenteUmaComponente()
        {
            for (var semente = 1; semente <= 30; semente++)
            {
                var rede = CentralidadeTests.CriarRedeAleatoria(semente);

                var ids = AnaliseRede.ObterComponentesConexas(rede)
                    .SelectMany(componente => componente.Select(autor => autor.Id))
                    .ToList();

                Assert.Equal(rede.Autores.Count, ids.Count);
                Assert.Equal(ids.Count, ids.Distinct().Count());
            }
        }

        [Fact]
        public void ResumoEstrutural_ConsideraIsoladosEDensidade()
        {
            // A-B-C, D-E e F isolado (n = 6, |E| = 3)
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["B", "C"], ["D", "E"]);
            rede.ObterOuCriarAutor("F");

            var resumo = BuscasRede.ObterResumoEstrutural(rede);

            Assert.Equal(3, resumo.QuantidadeComponentes);
            Assert.Equal(3, resumo.TamanhoMaiorComponente);
            Assert.Equal(1, resumo.AutoresIsolados);
            Assert.Equal(0.5, resumo.FracaoNaMaiorComponente, Precisao);
            Assert.Equal(2.0 * 3 / (6 * 5), resumo.Densidade, Precisao);
        }

        [Fact]
        public void ResumoEstrutural_RedeVaziaEUmAutorSoNaoDividemPorZero()
        {
            var vazio = BuscasRede.ObterResumoEstrutural(new RedeCoautoria());
            Assert.Equal(0, vazio.QuantidadeComponentes);
            Assert.Equal(0.0, vazio.FracaoNaMaiorComponente, Precisao);
            Assert.Equal(0.0, vazio.Densidade, Precisao);

            var rede = new RedeCoautoria();
            rede.ObterOuCriarAutor("Sozinho");
            var unico = BuscasRede.ObterResumoEstrutural(rede);
            Assert.Equal(1, unico.QuantidadeComponentes);
            Assert.Equal(1, unico.AutoresIsolados);
            Assert.Equal(1.0, unico.FracaoNaMaiorComponente, Precisao);
            Assert.Equal(0.0, unico.Densidade, Precisao);
        }

        // ---------- Diâmetro e distância média ----------

        [Fact]
        public void EstatisticasDeDistancia_CaminhoDeCincoAutores()
        {
            var rede = RedeDeTeste.CriarCaminho("A", "B", "C", "D", "E");

            var estatisticas = BuscasRede.CalcularEstatisticasDeDistancia(rede);

            Assert.NotNull(estatisticas);
            Assert.Equal(4, estatisticas.Diametro);
            Assert.Equal(2.0, estatisticas.DistanciaMedia, Precisao); // soma das distâncias dos 10 pares = 20
            Assert.Equal(5, estatisticas.AutoresNaComponente);
        }

        [Fact]
        public void EstatisticasDeDistancia_UsamSomenteAMaiorComponente()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["B", "C"], ["D", "E"]);

            var estatisticas = BuscasRede.CalcularEstatisticasDeDistancia(rede);

            Assert.NotNull(estatisticas);
            Assert.Equal(3, estatisticas.AutoresNaComponente);
            Assert.Equal(2, estatisticas.Diametro);
            Assert.Equal(4.0 / 3.0, estatisticas.DistanciaMedia, Precisao); // pares: 1, 1, 2 -> 4/3
        }

        [Fact]
        public void EstatisticasDeDistancia_SemArestasRetornaNulo()
        {
            Assert.Null(BuscasRede.CalcularEstatisticasDeDistancia(new RedeCoautoria()));

            var rede = new RedeCoautoria();
            rede.ObterOuCriarAutor("Sozinho");
            Assert.Null(BuscasRede.CalcularEstatisticasDeDistancia(rede));
        }

        [Fact]
        public void DadosExemplo_DiametroEDistanciaMedia()
        {
            var estatisticas = BuscasRede.CalcularEstatisticasDeDistancia(DadosExemplo.CriarRede());

            Assert.NotNull(estatisticas);
            Assert.Equal(8, estatisticas.AutoresNaComponente);
            Assert.Equal(3, estatisticas.Diametro);
            Assert.Equal(1.75, estatisticas.DistanciaMedia, Precisao);
        }

        // ---------- Consistência entre as buscas ----------

        [Fact]
        public void Buscas_DistanciasECaminhosSaoConsistentesEmRedesAleatorias()
        {
            for (var semente = 1; semente <= 30; semente++)
            {
                var rede = CentralidadeTests.CriarRedeAleatoria(semente);

                foreach (var origem in rede.Autores)
                {
                    var distancias = BuscasRede.CalcularDistancias(rede, origem.Id);

                    foreach (var destino in rede.Autores)
                    {
                        var caminho = BuscasRede.ObterCaminhoMinimo(rede, origem.Id, destino.Id);

                        if (!distancias.TryGetValue(destino.Id, out var distancia))
                        {
                            Assert.Null(caminho);
                            continue;
                        }

                        Assert.NotNull(caminho);
                        Assert.Equal(distancia + 1, caminho.Count);
                        Assert.Equal(origem.Id, caminho[0].Id);
                        Assert.Equal(destino.Id, caminho[^1].Id);

                        // Cada par consecutivo do caminho precisa ser uma coautoria real.
                        for (var i = 0; i + 1 < caminho.Count; i++)
                        {
                            var ehVizinho = rede.ObterVizinhos(caminho[i].Id)
                                .Any(item => item.Vizinho.Id == caminho[i + 1].Id);
                            Assert.True(ehVizinho);
                        }
                    }
                }
            }
        }
    }
}
