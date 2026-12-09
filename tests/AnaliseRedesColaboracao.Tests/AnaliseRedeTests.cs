using AnaliseRedesColaboracao.Algorithms;

namespace AnaliseRedesColaboracao.Tests;

public class AnaliseRedeTests
{
    [Fact]
    public void PropagacaoDeRotulos_IdentificaDoisGruposDesconectados()
    {
        var rede = RedeDeTeste.CriarSimples(
            ["A", "B", "C"],
            ["D", "E", "F"]);

        var comunidades = AnaliseRede.DetectarComunidadesPorPropagacaoDeRotulos(rede);

        var grupos = comunidades
            .Select(comunidade => string.Join(",",
                comunidade.Select(autor => autor.Nome).OrderBy(nome => nome)))
            .OrderBy(grupo => grupo)
            .ToArray();

        Assert.Equal(new[] { "A,B,C", "D,E,F" }, grupos);
    }

    [Fact]
    public void ConexoesEntreAreas_ContaAutoresQuePublicaramNasDuasAreas()
    {
        var rede = RedeDeTeste.CriarDetalhada(
            (2020, "AoS", ["Ana", "Bruno"]),
            (2021, "JASA", ["Ana", "Carla"]),
            (2020, "AoS", ["Diego", "Bruno"]),
            (2021, "JASA", ["Diego", "Carla"]));

        var conexoes = AnaliseRede.ObterConexoesEntreAreas(rede);

        var conexao = Assert.Single(conexoes);
        Assert.Equal("AoS", conexao.AreaA);
        Assert.Equal("JASA", conexao.AreaB);
        Assert.Equal(2, conexao.AutoresCompartilhados);
    }

    [Fact]
    public void RecorteTemporal_ReconstroiSomenteAutoresEPublicacoesDoIntervalo()
    {
        var rede = RedeDeTeste.CriarDetalhada(
            (2020, "AoS", ["A", "B"]),
            (2021, "JASA", ["B", "C"]),
            (2022, "AoS", ["C", "D"]));

        var recorte = rede.CriarVisaoTemporal(2020, 2021);

        Assert.Equal(2, recorte.Publicacoes.Count);
        Assert.Equal(3, recorte.Autores.Count);
        Assert.Equal(2, recorte.Arestas.Count);
        Assert.DoesNotContain(recorte.Autores, autor => autor.Nome == "D");
    }
}
