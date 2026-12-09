using AnaliseRedesColaboracao.Data;
using AnaliseRedesColaboracao.Graph;
using AnaliseRedesColaboracao.Web;
using System.Text.Json;

namespace AnaliseRedesColaboracao.Tests
{
    public class ApiRedeTests
    {
        private const int Precisao = 6;

        [Fact]
        public void MontarRede_ResumoConfereComOsDadosDeExemplo()
        {
            var dto = ApiRede.MontarRede(DadosExemplo.CriarRede(), null, null);

            Assert.Equal(8, dto.Resumo.Autores);
            Assert.Equal(8, dto.Resumo.Publicacoes);
            Assert.Equal(1, dto.Resumo.Componentes);
            Assert.Equal(8, dto.Resumo.MaiorComponente);
            Assert.Equal(0, dto.Resumo.Isolados);
            Assert.Equal(3, dto.Resumo.Diametro);
            Assert.Equal(1.75, dto.Resumo.DistanciaMedia!.Value, Precisao);
            Assert.Equal(2021, dto.AnoMin);
            Assert.Equal(2025, dto.AnoMax);
            Assert.Equal(dto.Resumo.Relacoes, dto.Arestas.Count);
        }

        [Fact]
        public void MontarRede_AutoresVemOrdenadosPorIntermediacaoComMetricasCorretas()
        {
            var dto = ApiRede.MontarRede(DadosExemplo.CriarRede(), null, null);

            Assert.Equal("Daniel Lima", dto.Autores[0].Nome);
            Assert.Equal(5, dto.Autores[0].Grau);
            Assert.Equal(4.0 / 7.0, dto.Autores[0].Intermediacao, Precisao);
            Assert.Equal(7.0 / 9.0, dto.Autores[0].Proximidade, Precisao);
        }

        [Fact]
        public void MontarRede_CadaAutorTemComunidadeEComponente()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["C", "D", "E"]);
            var dto = ApiRede.MontarRede(rede, null, null);

            Assert.Equal(2, dto.Resumo.Componentes);
            var componentes = dto.Autores.Select(autor => autor.Componente).Distinct().Order().ToList();
            Assert.Equal([0, 1], componentes);
            // A maior componente (C, D, E) recebe o índice 0.
            Assert.Equal(0, dto.Autores.Single(autor => autor.Nome == "C").Componente);
            Assert.True(dto.Autores.All(autor => autor.Comunidade >= 0 && autor.Comunidade < dto.Resumo.Comunidades));
        }

        [Fact]
        public void MontarRede_RecorteTemporalRecalculaTudoMasMantemAEvolucaoCompleta()
        {
            var rede = RedeDeTeste.CriarDetalhada(
                (2021, "X", ["A", "B"]),
                (2022, "X", ["B", "C"]),
                (2023, "Y", ["C", "D"]));

            var dto = ApiRede.MontarRede(rede, 2021, 2022);

            Assert.Equal(3, dto.Resumo.Autores);
            Assert.Equal(2, dto.Resumo.Publicacoes);
            Assert.Equal(2021, dto.AnoMin);
            Assert.Equal(2023, dto.AnoMax); // limites da rede inteira, para o controle não mudar de escala
            Assert.Equal([2021, 2022, 2023], dto.Evolucao.Select(item => item.Ano));
            Assert.Single(dto.Areas); // só a área X aparece no período
            Assert.Equal("X", dto.Areas[0].Area);
            Assert.Equal(1.0, dto.Autores.Single(autor => autor.Nome == "B").Intermediacao, Precisao);
        }

        [Fact]
        public void MontarRede_PeriodoInvalidoLancaArgumentException()
        {
            Assert.Throws<ArgumentException>(() => ApiRede.MontarRede(DadosExemplo.CriarRede(), 2025, 2021));
        }

        [Fact]
        public void MontarRede_PeriodoSemPublicacoesRetornaRedeVazia()
        {
            var dto = ApiRede.MontarRede(DadosExemplo.CriarRede(), 1990, 1991);

            Assert.Empty(dto.Autores);
            Assert.Empty(dto.Arestas);
            Assert.Equal(0, dto.Resumo.Componentes);
            Assert.Null(dto.Resumo.Diametro);
        }

        [Fact]
        public void MontarRede_RedeVaziaNaoQuebra()
        {
            var dto = ApiRede.MontarRede(new RedeCoautoria(), null, null);

            Assert.Null(dto.AnoMin);
            Assert.Empty(dto.Evolucao);
            Assert.Empty(dto.Autores);
        }

        [Fact]
        public void MontarRede_SerializaParaJsonComNomesEmCamelCase()
        {
            var dto = ApiRede.MontarRede(DadosExemplo.CriarRede(), null, null);

            var json = JsonSerializer.Serialize(dto, ApiRede.Json);
            using var documento = JsonDocument.Parse(json);
            var raiz = documento.RootElement;

            Assert.Equal(8, raiz.GetProperty("resumo").GetProperty("autores").GetInt32());
            var primeiro = raiz.GetProperty("autores")[0];
            Assert.Equal("Daniel Lima", primeiro.GetProperty("nome").GetString());
            var aresta = raiz.GetProperty("arestas")[0];
            Assert.True(aresta.GetProperty("porAno").EnumerateObject().Any());
            Assert.True(aresta.GetProperty("porArea").EnumerateObject().Any());
        }

        [Fact]
        public void MontarCaminho_RetornaOCaminhoMinimoDentroDoPeriodo()
        {
            var rede = DadosExemplo.CriarRede();

            var dto = ApiRede.MontarCaminho(
                rede, RedeDeTeste.Id(rede, "Elisa Rocha"), RedeDeTeste.Id(rede, "Ana Martins"), null, null);

            Assert.Equal(3, dto.Distancia);
            Assert.Equal(["Elisa Rocha", "Gabriela Nunes", "Daniel Lima", "Ana Martins"], dto.Caminho.Select(autor => autor.Nome));
        }

        [Fact]
        public void MontarCaminho_AutoresEmComponentesDiferentesRetornaDistanciaNula()
        {
            var rede = RedeDeTeste.CriarSimples(["A", "B"], ["C", "D"]);

            var dto = ApiRede.MontarCaminho(rede, RedeDeTeste.Id(rede, "A"), RedeDeTeste.Id(rede, "C"), null, null);

            Assert.Null(dto.Distancia);
            Assert.Empty(dto.Caminho);
        }

        [Fact]
        public void MontarCaminho_AutorForaDoPeriodoLancaArgumentException()
        {
            var rede = RedeDeTeste.CriarDetalhada(
                (2021, "X", ["A", "B"]),
                (2022, "X", ["B", "C"]));

            var completo = ApiRede.MontarCaminho(rede, RedeDeTeste.Id(rede, "A"), RedeDeTeste.Id(rede, "C"), null, null);
            Assert.Equal(2, completo.Distancia);

            // Em 2021 o autor C ainda não existe: o pedido é inválido para aquele período.
            Assert.Throws<ArgumentException>(() =>
                ApiRede.MontarCaminho(rede, RedeDeTeste.Id(rede, "A"), RedeDeTeste.Id(rede, "C"), 2021, 2021));
        }

        [Fact]
        public void CadastrarPublicacao_CriaAutoresNovosEAtualizaARede()
        {
            var rede = DadosExemplo.CriarRede();

            var quantidade = ApiRede.CadastrarPublicacao(rede, "Novo trabalho", 2026, "Ciencia de Dados", [" Ana Martins ", "Zélia Prado", "ana martins"]);

            Assert.Equal(2, quantidade); // espaços e repetições (sem diferenciar maiúsculas) são descartados
            Assert.Equal(9, rede.Publicacoes.Count);
            Assert.Equal(9, rede.Autores.Count);
        }

        [Fact]
        public void CadastrarPublicacao_EntradaInvalidaNaoDeixaAutoresSoltos()
        {
            var rede = DadosExemplo.CriarRede();
            var autoresAntes = rede.Autores.Count;

            Assert.Throws<ArgumentException>(() => ApiRede.CadastrarPublicacao(rede, "", 2026, "Area", ["Novo Autor"]));
            Assert.Throws<ArgumentOutOfRangeException>(() => ApiRede.CadastrarPublicacao(rede, "Titulo", 1800, "Area", ["Novo Autor"]));
            Assert.Throws<ArgumentException>(() => ApiRede.CadastrarPublicacao(rede, "Titulo", 2026, "  ", ["Novo Autor"]));
            Assert.Throws<ArgumentException>(() => ApiRede.CadastrarPublicacao(rede, "Titulo", 2026, "Area", []));
            Assert.Throws<ArgumentException>(() => ApiRede.CadastrarPublicacao(rede, "Titulo", 2026, "Area", [" ", ""]));

            Assert.Equal(autoresAntes, rede.Autores.Count);
            Assert.Equal(8, rede.Publicacoes.Count);
        }

    }
}
