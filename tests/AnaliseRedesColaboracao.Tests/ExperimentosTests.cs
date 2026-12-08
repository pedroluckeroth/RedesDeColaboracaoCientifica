using AnaliseRedesColaboracao.Algorithms;
using AnaliseRedesColaboracao.Data;
using AnaliseRedesColaboracao.Experimentos;
using Xunit;

namespace AnaliseRedesColaboracao.Tests;

public class ExperimentosTests
{
    // Dois triângulos (A,B,C) e (D,E,F) ligados pela aresta C-D.
    private static Graph.RedeCoautoria DoisTriangulosComPonte() => RedeDeTeste.CriarSimples(
        ["A", "B"], ["B", "C"], ["A", "C"],
        ["D", "E"], ["E", "F"], ["D", "F"],
        ["C", "D"]);

    [Fact]
    public void Modularidade_DeDoisTriangulosLigadosPorUmaPonte()
    {
        var rede = DoisTriangulosComPonte();
        var comunidades = new IReadOnlyList<Domain.Autor>[]
        {
            rede.Autores.Where(a => "ABC".Contains(a.Nome)).ToList(),
            rede.Autores.Where(a => "DEF".Contains(a.Nome)).ToList(),
        };

        // m = 7; cada triângulo tem 3 arestas internas e força total 7: Q = 2 * (3/7 - (7/14)^2)
        Assert.Equal(2 * (3.0 / 7 - 0.25), QualidadeDeComunidades.Modularidade(rede, comunidades), 9);
    }

    [Fact]
    public void Modularidade_DeUmaUnicaComunidadeEhZero()
    {
        var rede = DoisTriangulosComPonte();
        var todos = new IReadOnlyList<Domain.Autor>[] { rede.Autores.ToList() };

        Assert.Equal(0.0, QualidadeDeComunidades.Modularidade(rede, todos), 9);
    }

    [Fact]
    public void Modularidade_DeRedeSemArestasEhZero()
    {
        var rede = new Graph.RedeCoautoria();
        rede.ObterOuCriarAutor("Sozinho");

        Assert.Equal(0.0, QualidadeDeComunidades.Modularidade(rede, [rede.Autores.ToList()]));
    }

    [Fact]
    public void Spearman_DetectaRelacoesMonotonasInversasEEmpates()
    {
        Assert.Equal(1.0, Estatistica.CorrelacaoDeSpearman([1, 2, 3, 4], [10, 20, 30, 400]), 9);
        Assert.Equal(-1.0, Estatistica.CorrelacaoDeSpearman([1, 2, 3, 4], [9, 7, 5, 1]), 9);
        Assert.True(double.IsNaN(Estatistica.CorrelacaoDeSpearman([1, 1, 1], [1, 2, 3]))); // sem variação
        // com empates: postos médios (1; 2,5; 2,5; 4) contra (1, 2, 3, 4)
        Assert.Equal(0.9486832980505138, Estatistica.CorrelacaoDeSpearman([1, 2, 2, 3], [1, 2, 3, 4]), 9);
    }

    [Fact]
    public void Mediana_FuncionaComQuantidadeParEImpar()
    {
        Assert.Equal(3.0, Estatistica.Mediana([5, 1, 3]));
        Assert.Equal(2.5, Estatistica.Mediana([4, 1, 2, 3]));
    }

    [Fact]
    public void SobreposicaoNoTopo_ContaOsAutoresEmComum()
    {
        Assert.Equal(2, Estatistica.SobreposicaoNoTopo(["a", "b", "c", "d"], ["b", "x", "a", "d"], 3));
    }

    [Fact]
    public void IntermediacaoDeReferencia_ConfereComOMotorDoProjeto()
    {
        foreach (var rede in new[] { DoisTriangulosComPonte(), DadosExemplo.CriarRede(), RedeDeTeste.CriarSimples(["A", "B", "C"], ["C", "D"], ["X", "Y"]) })
        {
            var esperado = Centralidade.CalcularIntermediacao(rede);
            var ingenua = AlgoritmosDeReferencia.IntermediacaoIngenua(rede);
            var sequencial = AlgoritmosDeReferencia.IntermediacaoSequencial(rede);

            foreach (var (id, valor) in esperado)
            {
                Assert.Equal(valor, ingenua[id], 9);
                Assert.Equal(valor, sequencial[id], 9);
            }
        }
    }

    [Fact]
    public void CriarSubRede_RespeitaOLimiteDeAutores()
    {
        var rede = ImportadorCsv.ImportarTexto(
            "titulo,ano,area,autores\nP1,2020,X,A|B|C\nP2,2020,X,D|E|F\nP3,2021,X,G|H|I\n").Rede;

        var sub = AlgoritmosDeReferencia.CriarSubRede(rede, 6);

        Assert.Equal(6, sub.Autores.Count);
        Assert.Equal(2, sub.Publicacoes.Count);
    }

    [Fact]
    public void Executar_GeraORelatorioComTodasAsSecoes()
    {
        var arquivo = Path.Combine(Path.GetTempPath(), $"experimentos-{Guid.NewGuid():N}.md");
        try
        {
            var carregada = BaseDeDados.Carregar(["--demo"]);

            ExperimentosDeDesempenho.Executar(carregada.Rede, carregada.Fonte, arquivo, new StringWriter());

            var texto = File.ReadAllText(arquivo);
            for (var secao = 1; secao <= 5; secao++)
                Assert.Contains($"## {secao}. ", texto);
            Assert.Contains("## Complexidade dos algoritmos usados", texto);
        }
        finally
        {
            File.Delete(arquivo);
        }
    }
}
