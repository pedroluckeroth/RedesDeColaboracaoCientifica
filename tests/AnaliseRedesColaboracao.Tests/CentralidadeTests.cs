using AnaliseRedesColaboracao.Algorithms;
using AnaliseRedesColaboracao.Data;
using AnaliseRedesColaboracao.Graph;
using Xunit;

namespace AnaliseRedesColaboracao.Tests
{
    public class CentralidadeTests
    {
        private const int Precisao = 6;

        // ---------- Redes pequenas com resultado conhecido ----------

        [Fact]
        public void Caminho_ProximidadeEIntermediacaoConferemComCalculoManual()
        {
            // A - B - C - D - E
            var rede = RedeDeTeste.CriarCaminho("A", "B", "C", "D", "E");
            var proximidade = Centralidade.CalcularProximidade(rede);
            var intermediacao = Centralidade.CalcularIntermediacao(rede);

            // Distâncias de A: 1+2+3+4 = 10; de B: 1+1+2+3 = 7; de C: 1+1+2+2 = 6.
            Assert.Equal(4.0 / 10.0, proximidade[RedeDeTeste.Id(rede, "A")], Precisao);
            Assert.Equal(4.0 / 7.0, proximidade[RedeDeTeste.Id(rede, "B")], Precisao);
            Assert.Equal(4.0 / 6.0, proximidade[RedeDeTeste.Id(rede, "C")], Precisao);
            Assert.Equal(4.0 / 7.0, proximidade[RedeDeTeste.Id(rede, "D")], Precisao);

            // Pares que passam por B: (A,C), (A,D), (A,E) = 3; por C: (A,D), (A,E), (B,D), (B,E) = 4.
            // Máximo possível = (n-1)(n-2)/2 = 6.
            Assert.Equal(0.0, intermediacao[RedeDeTeste.Id(rede, "A")], Precisao);
            Assert.Equal(3.0 / 6.0, intermediacao[RedeDeTeste.Id(rede, "B")], Precisao);
            Assert.Equal(4.0 / 6.0, intermediacao[RedeDeTeste.Id(rede, "C")], Precisao);
            Assert.Equal(3.0 / 6.0, intermediacao[RedeDeTeste.Id(rede, "D")], Precisao);
            Assert.Equal(0.0, intermediacao[RedeDeTeste.Id(rede, "E")], Precisao);
        }

        [Fact]
        public void Estrela_CentroTemIntermediacaoMaximaEFolhasZero()
        {
            var rede = RedeDeTeste.CriarSimples(
                ["Centro", "F1"], ["Centro", "F2"], ["Centro", "F3"], ["Centro", "F4"]);

            var intermediacao = Centralidade.CalcularIntermediacao(rede);
            var proximidade = Centralidade.CalcularProximidade(rede);

            Assert.Equal(1.0, intermediacao[RedeDeTeste.Id(rede, "Centro")], Precisao);
            Assert.Equal(0.0, intermediacao[RedeDeTeste.Id(rede, "F1")], Precisao);
            Assert.Equal(1.0, proximidade[RedeDeTeste.Id(rede, "Centro")], Precisao);
            Assert.Equal(4.0 / 7.0, proximidade[RedeDeTeste.Id(rede, "F1")], Precisao); // 1+2+2+2 = 7
        }

        [Fact]
        public void Ciclo_DoisCaminhosMinimosDividemAIntermediacao()
        {
            // A-B-C-D-A: entre vértices opostos há dois caminhos mínimos, cada um com metade do crédito.
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["B", "C"], ["C", "D"], ["D", "A"]);

            var normalizada = Centralidade.CalcularIntermediacao(rede);
            var bruta = Centralidade.CalcularIntermediacao(rede, normalizar: false);

            foreach (var nome in new[] { "A", "B", "C", "D" })
            {
                var id = RedeDeTeste.Id(rede, nome);
                Assert.Equal(0.5, bruta[id], Precisao);
                Assert.Equal(0.5 / 3.0, normalizada[id], Precisao); // (n-1)(n-2)/2 = 3
            }
        }

        [Fact]
        public void PublicacaoComVariosAutores_FormaClique()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B", "C", "D"]);

            var ranking = Centralidade.ObterRankingCompleto(rede);

            Assert.Equal(4, ranking.Count);
            Assert.Equal(6, rede.Arestas.Count); // k(k-1)/2
            foreach (var item in ranking)
            {
                Assert.Equal(3, item.Grau);
                Assert.Equal(3, item.Forca);
                Assert.Equal(1.0, item.CentralidadeDeGrau, Precisao);
                Assert.Equal(1.0, item.Proximidade, Precisao);
                Assert.Equal(0.0, item.Intermediacao, Precisao);
            }
        }

        [Fact]
        public void RedeDesconexa_ProximidadeUsaVariacaoDeWassermanFaust()
        {
            // A-B-C e D-E (n = 5)
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["B", "C"], ["D", "E"]);
            var proximidade = Centralidade.CalcularProximidade(rede);

            // B alcança 2 autores, soma 2: (2/4) * (2/2) = 0.5
            Assert.Equal(0.5, proximidade[RedeDeTeste.Id(rede, "B")], Precisao);
            // A alcança 2 autores, soma 3: (2/4) * (2/3)
            Assert.Equal(1.0 / 3.0, proximidade[RedeDeTeste.Id(rede, "A")], Precisao);
            // D alcança 1 autor, soma 1: (1/4) * (1/1)
            Assert.Equal(0.25, proximidade[RedeDeTeste.Id(rede, "D")], Precisao);
        }

        [Fact]
        public void AutorIsolado_TemTodasAsMetricasZeradas()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"]);
            rede.ObterOuCriarAutor("Isolado");

            var ranking = Centralidade.ObterRankingCompleto(rede);
            var isolado = ranking.Single(item => item.Autor.Nome == "Isolado");

            Assert.Equal(0, isolado.Grau);
            Assert.Equal(0, isolado.Forca);
            Assert.Equal(0.0, isolado.CentralidadeDeGrau, Precisao);
            Assert.Equal(0.0, isolado.Proximidade, Precisao);
            Assert.Equal(0.0, isolado.Intermediacao, Precisao);

            // A e B alcançam 1 autor em 2 possíveis: (1/2) * (1/1)
            var a = ranking.Single(item => item.Autor.Nome == "A");
            Assert.Equal(0.5, a.Proximidade, Precisao);
        }

        [Fact]
        public void Forca_SomaOsPesosDasArestas()
        {
            // A e B publicaram 2 vezes juntos; B e C, 1 vez.
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["A", "B"], ["B", "C"]);

            var ranking = Centralidade.ObterRankingCompleto(rede);

            var b = ranking.Single(item => item.Autor.Nome == "B");
            var a = ranking.Single(item => item.Autor.Nome == "A");
            Assert.Equal(2, b.Grau);   // dois colaboradores distintos
            Assert.Equal(3, b.Forca);  // 2 + 1 publicações em parceria
            Assert.Equal(1, a.Grau);
            Assert.Equal(2, a.Forca);
            Assert.Equal("B", ranking[0].Autor.Nome); // única ponte da rede
        }

        // ---------- Casos de borda ----------

        [Fact]
        public void RedeVazia_NaoLancaExcecaoERetornaVazio()
        {
            var rede = new RedeCoautoria();

            Assert.Empty(Centralidade.CalcularProximidade(rede));
            Assert.Empty(Centralidade.CalcularIntermediacao(rede));
            Assert.Empty(Centralidade.ObterRankingCompleto(rede));
        }

        [Fact]
        public void UmUnicoAutor_RetornaZeros()
        {
            var rede = new RedeCoautoria();
            var autor = rede.ObterOuCriarAutor("Sozinho");

            Assert.Equal(0.0, Centralidade.CalcularProximidade(rede)[autor.Id], Precisao);
            Assert.Equal(0.0, Centralidade.CalcularIntermediacao(rede)[autor.Id], Precisao);
        }

        [Fact]
        public void DoisAutores_NaoDividePorZero()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"]);

            var intermediacao = Centralidade.CalcularIntermediacao(rede);
            var proximidade = Centralidade.CalcularProximidade(rede);

            Assert.Equal(0.0, intermediacao[RedeDeTeste.Id(rede, "A")], Precisao);
            Assert.Equal(1.0, proximidade[RedeDeTeste.Id(rede, "A")], Precisao);
        }

        [Fact]
        public void PublicacaoComUmAutor_NaoCriaArestaNemLaco()
        {
            var rede = RedeDeTeste.CriarSimples(["Solo"]);

            Assert.Single(rede.Autores);
            Assert.Empty(rede.Arestas);
        }

        [Fact]
        public void RankingCompleto_EhDeterministicoEmCasosDeEmpate()
        {
            var rede = RedeDeTeste.CriarSimples(["Zeca", "Ana"], ["Bia", "Caio"]);

            var primeira = Centralidade.ObterRankingCompleto(rede).Select(item => item.Autor.Nome).ToList();
            var segunda = Centralidade.ObterRankingCompleto(rede).Select(item => item.Autor.Nome).ToList();

            Assert.Equal(["Ana", "Bia", "Caio", "Zeca"], primeira); // empate total: desempata por nome
            Assert.Equal(primeira, segunda);
        }

        // ---------- Recortes temporais ----------

        [Fact]
        public void RecorteTemporal_RecalculaAsMetricasSomenteComAsPublicacoesDoPeriodo()
        {
            var rede = RedeDeTeste.CriarDetalhada(
                (2021, "X", ["A", "B"]),
                (2022, "X", ["B", "C"]),
                (2023, "X", ["C", "D"]));

            var completa = Centralidade.CalcularIntermediacao(rede);
            Assert.Equal(2.0 / 3.0, completa[RedeDeTeste.Id(rede, "B")], Precisao); // 2 pares / 3

            var recorte = rede.CriarVisaoTemporal(2021, 2022);
            var intermediacaoRecorte = Centralidade.CalcularIntermediacao(recorte);

            Assert.Equal(3, recorte.Autores.Count); // D ainda não publicou
            Assert.Equal(1.0, intermediacaoRecorte[RedeDeTeste.Id(rede, "B")], Precisao); // ponte de A-B-C
        }

        // ---------- Validação contra implementação ingênua ----------

        [Fact]
        public void Intermediacao_ConfereComCalculoIngenuoEmRedesAleatorias()
        {
            for (var semente = 1; semente <= 30; semente++)
            {
                var rede = CriarRedeAleatoria(semente);
                var esperado = IntermediacaoIngenua(rede);
                var obtido = Centralidade.CalcularIntermediacao(rede);

                Assert.Equal(esperado.Count, obtido.Count);
                foreach (var (id, valor) in esperado)
                    Assert.Equal(valor, obtido[id], 9);
            }
        }

        // ---------- Dados de demonstração do projeto ----------

        [Fact]
        public void DadosExemplo_DanielLimaEAPonteDaRede()
        {
            var rede = DadosExemplo.CriarRede();

            var ranking = Centralidade.ObterRankingCompleto(rede);
            var daniel = ranking[0];

            Assert.Equal("Daniel Lima", daniel.Autor.Nome);
            Assert.Equal(5, daniel.Grau);
            Assert.Equal(4.0 / 7.0, daniel.Intermediacao, Precisao);
            Assert.Equal(7.0 / 9.0, daniel.Proximidade, Precisao);

            var elisa = ranking.Single(item => item.Autor.Nome == "Elisa Rocha");
            Assert.Equal(7.0 / 15.0, elisa.Proximidade, Precisao);
            Assert.Equal(0.0, elisa.Intermediacao, Precisao);
        }

        [Fact]
        public void DadosExemplo_ValoresDeIntermediacaoDosDemaisAutores()
        {
            var rede = DadosExemplo.CriarRede();
            var intermediacao = Centralidade.CalcularIntermediacao(rede);

            Assert.Equal(13.0 / 42.0, intermediacao[RedeDeTeste.Id(rede, "Gabriela Nunes")], Precisao);
            Assert.Equal(2.0 / 21.0, intermediacao[RedeDeTeste.Id(rede, "Hugo Reis")], Precisao);
            Assert.Equal(1.0 / 42.0, intermediacao[RedeDeTeste.Id(rede, "Felipe Alves")], Precisao);
            Assert.Equal(0.0, intermediacao[RedeDeTeste.Id(rede, "Ana Martins")], Precisao);
        }

        // ---------- Auxiliares ----------

        internal static RedeCoautoria CriarRedeAleatoria(int semente)
        {
            var aleatorio = new Random(semente);
            var rede = new RedeCoautoria();
            var quantidade = aleatorio.Next(2, 15);
            var autores = Enumerable.Range(1, quantidade)
                .Select(i => rede.ObterOuCriarAutor($"Autor {i:D2}"))
                .ToList();

            var publicacoes = aleatorio.Next(1, 20);
            for (var p = 0; p < publicacoes; p++)
            {
                var tamanho = aleatorio.Next(1, 4);
                var ids = autores
                    .OrderBy(_ => aleatorio.Next())
                    .Take(tamanho)
                    .Select(autor => autor.Id)
                    .ToList();

                rede.AdicionarPublicacao($"Publicacao {p}", 2020, "Geral", ids);
            }

            return rede;
        }

        /// <summary>
        /// Intermediação por força bruta: para cada par (s, t) e cada v, usa
        /// sigma(s,v) * sigma(v,t) / sigma(s,t) quando v está em algum caminho mínimo.
        /// Mais lenta que Brandes, mas bem mais fácil de conferir.
        /// </summary>
        private static Dictionary<string, double> IntermediacaoIngenua(RedeCoautoria rede)
        {
            var ids = rede.Autores.Select(autor => autor.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
            var vizinhos = ids.ToDictionary(
                id => id,
                id => rede.ObterVizinhos(id).Select(item => item.Vizinho.Id).ToList());

            var distancia = new Dictionary<string, Dictionary<string, int>>();
            var caminhos = new Dictionary<string, Dictionary<string, double>>();

            foreach (var origem in ids)
            {
                var d = new Dictionary<string, int> { [origem] = 0 };
                var c = new Dictionary<string, double> { [origem] = 1 };
                var fila = new Queue<string>();
                fila.Enqueue(origem);

                while (fila.Count > 0)
                {
                    var u = fila.Dequeue();
                    foreach (var v in vizinhos[u])
                    {
                        if (!d.ContainsKey(v))
                        {
                            d[v] = d[u] + 1;
                            c[v] = 0;
                            fila.Enqueue(v);
                        }

                        if (d[v] == d[u] + 1)
                            c[v] += c[u];
                    }
                }

                distancia[origem] = d;
                caminhos[origem] = c;
            }

            var resultado = ids.ToDictionary(id => id, _ => 0.0);
            for (var i = 0; i < ids.Count; i++)
            {
                for (var j = i + 1; j < ids.Count; j++)
                {
                    var s = ids[i];
                    var t = ids[j];
                    if (!distancia[s].ContainsKey(t))
                        continue;

                    foreach (var v in ids)
                    {
                        if (v == s || v == t)
                            continue;

                        if (distancia[s].ContainsKey(v)
                            && distancia[v].ContainsKey(t)
                            && distancia[s][v] + distancia[v][t] == distancia[s][t])
                        {
                            resultado[v] += caminhos[s][v] * caminhos[v][t] / caminhos[s][t];
                        }
                    }
                }
            }

            var n = ids.Count;
            if (n > 2)
            {
                var maximo = (n - 1.0) * (n - 2.0) / 2.0;
                foreach (var id in ids)
                    resultado[id] /= maximo;
            }

            return resultado;
        }

    }
}
