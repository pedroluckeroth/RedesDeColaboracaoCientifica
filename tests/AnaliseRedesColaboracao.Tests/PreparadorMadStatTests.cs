using System;
using System.Collections.Generic;
using System.Text;

namespace AnaliseRedesColaboracao.Tests
{
    public class PreparadorMadStatTests: IDisposable
    {
        private readonly string _pasta = Path.Combine(Path.GetTempPath(), "madstat-teste-" + Guid.NewGuid().ToString("N"));

        public PreparadorMadStatTests() => Directory.CreateDirectory(_pasta);

        public void Dispose() => Directory.Delete(_pasta, true);

        [Fact]
        public void LeitorRData_LeVetoresFatoresETextosComNA()
        {
            var caminho = Path.Combine(_pasta, "x.RData");
            Escrever(caminho,
                ("tabela", DataFrame(
                    ("numero", new Inteiros(1, 2, 3)),
                    ("valor", new Reais(1.5, double.NaN, -2)),
                    ("nome", Texto("João", null, "c")),
                    ("grupo", Fator(["A", "B"], 2, 1, int.MinValue)))),
                ("solto", new Inteiros(7)));

            var objetos = LeitorRData.LerArquivo(caminho);
            var colunas = objetos["tabela"].Colunas;

            Assert.Equal([1, 2, 3], colunas["numero"].Inteiros);
            Assert.Equal(1.5, colunas["valor"].Reais[0]);
            Assert.True(double.IsNaN(colunas["valor"].Reais[1]));
            Assert.Equal(["João", null, "c"], colunas["nome"].Textos);
            Assert.Equal(["B", "A", null], colunas["grupo"].Textos);
            Assert.Equal([7], objetos["solto"].Inteiros);
        }

        [Fact]
        public void LeitorRData_RejeitaArquivoQueNaoEhRData()
        {
            var caminho = Path.Combine(_pasta, "ruim.RData");
            using (var arquivo = File.Create(caminho))
            using (var gzip = new System.IO.Compression.GZipStream(arquivo, System.IO.Compression.CompressionMode.Compress))
                gzip.Write("isto nao e R"u8);

            Assert.Throws<InvalidDataException>(() => LeitorRData.LerArquivo(caminho));
        }

        // Base sintética no formato da MADStat: 4 artigos; um fora do período, outro fora dos periódicos escolhidos.
        private string CriarBaseSintetica()
        {
            var pasta = Path.Combine(_pasta, "Full data");
            Directory.CreateDirectory(pasta);
            File.WriteAllText(Path.Combine(pasta, "author_name.txt"), "Ana Silva\nBruno Lima\nana silva\nCarla Souza\nDaniel Rocha\n");

            // (autor, artigo, ano, periódico)
            var ligacoes = new (int Autor, int Artigo, double Ano, int Revista)[]
            {
            (1, 1, 2010, 1), (2, 1, 2010, 1), (4, 1, 2010, 1),
            (3, 2, 2012, 1), (2, 2, 2012, 1),   // "ana silva" (id 3) é outra pessoa com o mesmo nome do id 1
            (4, 3, 1999, 1), (5, 3, 1999, 1),   // fora do período
            (5, 4, 2011, 2), (1, 4, 2011, 2),   // fora dos periódicos escolhidos
            };
            Escrever(Path.Combine(pasta, "AuthorPaperInfo.RData"), ("AuPapMat", DataFrame(
                ("idxAu", new Inteiros(ligacoes.Select(l => l.Autor).ToArray())),
                ("idxPap", new Inteiros(ligacoes.Select(l => l.Artigo).ToArray())),
                ("year", new Reais(ligacoes.Select(l => l.Ano).ToArray())),
                ("journal", Fator(["JA", "JB"], ligacoes.Select(l => l.Revista).ToArray())))));
            Escrever(Path.Combine(pasta, "BibtexInfo.RData"),
                ("journal", DataFrame(("shortName", Texto("JA", "JB")), ("fullName", Texto("Journal A", "Journal, B")))),
                ("paper", DataFrame(("title", Texto("Primeiro  artigo", "Segundo \"artigo\"", "Terceiro", "Quarto")))));
            return pasta;
        }

        [Fact]
        public void Preparar_AplicaRecorteDesambiguaHomonimosEGeraCsvImportavel()
        {
            var pasta = CriarBaseSintetica();
            var saida = Path.Combine(_pasta, "saida.csv");

            var resultado = PreparadorMadStat.Preparar(pasta, saida, ["JA"], 2000, 2015);

            Assert.Equal(2, resultado.Artigos);
            Assert.Equal(4, resultado.Autores);
            Assert.Equal(2, resultado.AutoresComNomeRepetido);

            var importado = ImportadorCsv.ImportarArquivo(saida);
            Assert.Equal(0, importado.TotalDeProblemas);
            Assert.Equal(2, importado.PublicacoesImportadas);
            Assert.Equal(4, importado.Rede.Autores.Count); // os dois "Ana Silva" não foram fundidos
            Assert.Equal("Periódico", importado.Fonte.RotuloArea);
            Assert.All(importado.Rede.Publicacoes, p => Assert.Equal("Journal A", p.Area));
            Assert.Contains(importado.Rede.Publicacoes, p => p.Titulo == "Primeiro artigo"); // espaços colapsados
            Assert.Contains(importado.Rede.Publicacoes, p => p.Titulo == "Segundo \"artigo\""); // aspas preservadas
            Assert.Contains(importado.Rede.Autores, a => a.Nome == "Ana Silva (autor 1)");
            Assert.Contains(importado.Rede.Autores, a => a.Nome == "ana silva (autor 3)");
        }

        [Fact]
        public void Preparar_ComVariosPeriodicosUsaONomeCompletoComVirgulaEntreAspas()
        {
            var pasta = CriarBaseSintetica();
            var saida = Path.Combine(_pasta, "saida2.csv");

            PreparadorMadStat.Preparar(pasta, saida, ["JA", "JB"], 2000, 2015);

            var importado = ImportadorCsv.ImportarArquivo(saida);
            Assert.Equal(3, importado.PublicacoesImportadas);
            Assert.Contains(importado.Rede.Publicacoes, p => p.Area == "Journal, B");
        }

        [Fact]
        public void Preparar_ComPeriodicoDesconhecidoOuPeriodoInvalidoLancaArgumentException()
        {
            var pasta = CriarBaseSintetica();
            var saida = Path.Combine(_pasta, "x.csv");

            Assert.Throws<ArgumentException>(() => PreparadorMadStat.Preparar(pasta, saida, ["XYZ"]));
            Assert.Throws<ArgumentException>(() => PreparadorMadStat.Preparar(pasta, saida, ["JA"], 2015, 2001));
        }
        private readonly string _pasta = Path.Combine(Path.GetTempPath(), "madstat-teste-" + Guid.NewGuid().ToString("N"));

        public PreparadorMadStatTests() => Directory.CreateDirectory(_pasta);

        public void Dispose() => Directory.Delete(_pasta, true);

        [Fact]
        public void LeitorRData_LeVetoresFatoresETextosComNA()
        {
            var caminho = Path.Combine(_pasta, "x.RData");
            Escrever(caminho,
                ("tabela", DataFrame(
                    ("numero", new Inteiros(1, 2, 3)),
                    ("valor", new Reais(1.5, double.NaN, -2)),
                    ("nome", Texto("João", null, "c")),
                    ("grupo", Fator(["A", "B"], 2, 1, int.MinValue)))),
                ("solto", new Inteiros(7)));

            var objetos = LeitorRData.LerArquivo(caminho);
            var colunas = objetos["tabela"].Colunas;

            Assert.Equal([1, 2, 3], colunas["numero"].Inteiros);
            Assert.Equal(1.5, colunas["valor"].Reais[0]);
            Assert.True(double.IsNaN(colunas["valor"].Reais[1]));
            Assert.Equal(["João", null, "c"], colunas["nome"].Textos);
            Assert.Equal(["B", "A", null], colunas["grupo"].Textos);
            Assert.Equal([7], objetos["solto"].Inteiros);
        }

        [Fact]
        public void LeitorRData_RejeitaArquivoQueNaoEhRData()
        {
            var caminho = Path.Combine(_pasta, "ruim.RData");
            using (var arquivo = File.Create(caminho))
            using (var gzip = new System.IO.Compression.GZipStream(arquivo, System.IO.Compression.CompressionMode.Compress))
                gzip.Write("isto nao e R"u8);

            Assert.Throws<InvalidDataException>(() => LeitorRData.LerArquivo(caminho));
        }

        // Base sintética no formato da MADStat: 4 artigos; um fora do período, outro fora dos periódicos escolhidos.
        private string CriarBaseSintetica()
        {
            var pasta = Path.Combine(_pasta, "Full data");
            Directory.CreateDirectory(pasta);
            File.WriteAllText(Path.Combine(pasta, "author_name.txt"), "Ana Silva\nBruno Lima\nana silva\nCarla Souza\nDaniel Rocha\n");

            // (autor, artigo, ano, periódico)
            var ligacoes = new (int Autor, int Artigo, double Ano, int Revista)[]
            {
            (1, 1, 2010, 1), (2, 1, 2010, 1), (4, 1, 2010, 1),
            (3, 2, 2012, 1), (2, 2, 2012, 1),   // "ana silva" (id 3) é outra pessoa com o mesmo nome do id 1
            (4, 3, 1999, 1), (5, 3, 1999, 1),   // fora do período
            (5, 4, 2011, 2), (1, 4, 2011, 2),   // fora dos periódicos escolhidos
            };
            Escrever(Path.Combine(pasta, "AuthorPaperInfo.RData"), ("AuPapMat", DataFrame(
                ("idxAu", new Inteiros(ligacoes.Select(l => l.Autor).ToArray())),
                ("idxPap", new Inteiros(ligacoes.Select(l => l.Artigo).ToArray())),
                ("year", new Reais(ligacoes.Select(l => l.Ano).ToArray())),
                ("journal", Fator(["JA", "JB"], ligacoes.Select(l => l.Revista).ToArray())))));
            Escrever(Path.Combine(pasta, "BibtexInfo.RData"),
                ("journal", DataFrame(("shortName", Texto("JA", "JB")), ("fullName", Texto("Journal A", "Journal, B")))),
                ("paper", DataFrame(("title", Texto("Primeiro  artigo", "Segundo \"artigo\"", "Terceiro", "Quarto")))));
            return pasta;
        }

        [Fact]
        public void Preparar_AplicaRecorteDesambiguaHomonimosEGeraCsvImportavel()
        {
            var pasta = CriarBaseSintetica();
            var saida = Path.Combine(_pasta, "saida.csv");

            var resultado = PreparadorMadStat.Preparar(pasta, saida, ["JA"], 2000, 2015);

            Assert.Equal(2, resultado.Artigos);
            Assert.Equal(4, resultado.Autores);
            Assert.Equal(2, resultado.AutoresComNomeRepetido);

            var importado = ImportadorCsv.ImportarArquivo(saida);
            Assert.Equal(0, importado.TotalDeProblemas);
            Assert.Equal(2, importado.PublicacoesImportadas);
            Assert.Equal(4, importado.Rede.Autores.Count); // os dois "Ana Silva" não foram fundidos
            Assert.Equal("Periódico", importado.Fonte.RotuloArea);
            Assert.All(importado.Rede.Publicacoes, p => Assert.Equal("Journal A", p.Area));
            Assert.Contains(importado.Rede.Publicacoes, p => p.Titulo == "Primeiro artigo"); // espaços colapsados
            Assert.Contains(importado.Rede.Publicacoes, p => p.Titulo == "Segundo \"artigo\""); // aspas preservadas
            Assert.Contains(importado.Rede.Autores, a => a.Nome == "Ana Silva (autor 1)");
            Assert.Contains(importado.Rede.Autores, a => a.Nome == "ana silva (autor 3)");
        }

        [Fact]
        public void Preparar_ComVariosPeriodicosUsaONomeCompletoComVirgulaEntreAspas()
        {
            var pasta = CriarBaseSintetica();
            var saida = Path.Combine(_pasta, "saida2.csv");

            PreparadorMadStat.Preparar(pasta, saida, ["JA", "JB"], 2000, 2015);

            var importado = ImportadorCsv.ImportarArquivo(saida);
            Assert.Equal(3, importado.PublicacoesImportadas);
            Assert.Contains(importado.Rede.Publicacoes, p => p.Area == "Journal, B");
        }

        [Fact]
        public void Preparar_ComPeriodicoDesconhecidoOuPeriodoInvalidoLancaArgumentException()
        {
            var pasta = CriarBaseSintetica();
            var saida = Path.Combine(_pasta, "x.csv");

            Assert.Throws<ArgumentException>(() => PreparadorMadStat.Preparar(pasta, saida, ["XYZ"]));
            Assert.Throws<ArgumentException>(() => PreparadorMadStat.Preparar(pasta, saida, ["JA"], 2015, 2001));
        }

    }
}
