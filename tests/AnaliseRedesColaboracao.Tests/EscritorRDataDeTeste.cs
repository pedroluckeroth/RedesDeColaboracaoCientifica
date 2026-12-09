using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO.Compression;
using System.Text;

namespace AnaliseRedesColaboracao.Tests
{

    /// <summary>
    /// Gera arquivos .RData mínimos (XDR, versão 3, gzip) para testar o leitor sem depender do R.
    /// Cada valor é um <see cref="No"/>; um data.frame é uma lista com os atributos names, class e row.names.
    /// </summary>

    internal class EscritorRDataDeTeste
    {
        public abstract record No
        {
            public List<(string Nome, No Valor)> Atributos { get; } = [];

            public No Com(string nome, No valor)
            {
                Atributos.Add((nome, valor));
                return this;
            }
        }

        public sealed record Inteiros(params int[] Valores) : No;
        public sealed record Reais(params double[] Valores) : No;
        public sealed record Textos(params string?[] Valores) : No;
        public sealed record Lista(params No[] Itens) : No;

        public static Textos Texto(params string?[] valores) => new(valores);

        public static No Fator(string[] niveis, params int[] codigos) =>
            new Inteiros(codigos).Com("levels", new Textos(niveis)).Com("class", new Textos("factor"));

        public static No DataFrame(params (string Nome, No Coluna)[] colunas)
        {
            var linhas = colunas[0].Coluna switch
            {
                Inteiros i => i.Valores.Length,
                Reais r => r.Valores.Length,
                Textos t => t.Valores.Length,
                _ => 0,
            };
            return new Lista(colunas.Select(c => c.Coluna).ToArray())
                .Com("names", new Textos(colunas.Select(c => c.Nome).ToArray()))
                .Com("class", new Textos("data.frame"))
                .Com("row.names", new Inteiros(int.MinValue, -linhas));
        }

        public static void Escrever(string caminho, params (string Nome, No Objeto)[] objetos)
        {
            var buffer = new MemoryStream();
            buffer.Write("RDX3\nX\n"u8);
            Inteiro(buffer, 3);
            Inteiro(buffer, 0x00040100);
            Inteiro(buffer, 0x00030500);
            Inteiro(buffer, 5);
            buffer.Write("UTF-8"u8);

            var simbolos = new List<string>();
            foreach (var (nome, objeto) in objetos)
            {
                Inteiro(buffer, 2 | 0x400); // nó da pairlist com tag
                Simbolo(buffer, simbolos, nome);
                Escrever(buffer, simbolos, objeto);
            }

            Inteiro(buffer, 254); // fim da pairlist

            using var arquivo = File.Create(caminho);
            using var gzip = new GZipStream(arquivo, CompressionLevel.Fastest);
            gzip.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
        }

        private static void Escrever(MemoryStream s, List<string> simbolos, No no)
        {
            var atributos = no.Atributos.Count > 0 ? 0x200 : 0;
            switch (no)
            {
                case Inteiros i:
                    Inteiro(s, 13 | atributos);
                    Inteiro(s, i.Valores.Length);
                    foreach (var v in i.Valores) Inteiro(s, v);
                    break;
                case Reais r:
                    Inteiro(s, 14 | atributos);
                    Inteiro(s, r.Valores.Length);
                    foreach (var v in r.Valores)
                    {
                        Span<byte> bytes = stackalloc byte[8];
                        BinaryPrimitives.WriteDoubleBigEndian(bytes, v);
                        s.Write(bytes);
                    }

                    break;
                case Textos t:
                    Inteiro(s, 16 | atributos);
                    Inteiro(s, t.Valores.Length);
                    foreach (var v in t.Valores)
                    {
                        if (v is null)
                        {
                            Inteiro(s, 9);
                            Inteiro(s, -1);
                            continue;
                        }

                        var bytes = Encoding.UTF8.GetBytes(v);
                        Inteiro(s, 9 | (8 << 12)); // CHARSXP com a marca UTF-8
                        Inteiro(s, bytes.Length);
                        s.Write(bytes);
                    }

                    break;
                case Lista l:
                    Inteiro(s, 19 | atributos);
                    Inteiro(s, l.Itens.Length);
                    foreach (var item in l.Itens) Escrever(s, simbolos, item);
                    break;
            }

            if (atributos == 0)
                return;
            foreach (var (nome, valor) in no.Atributos)
            {
                Inteiro(s, 2 | 0x400);
                Simbolo(s, simbolos, nome);
                Escrever(s, simbolos, valor);
            }

            Inteiro(s, 254);
        }

        private static void Simbolo(MemoryStream s, List<string> simbolos, string nome)
        {
            var indice = simbolos.IndexOf(nome);
            if (indice >= 0)
            {
                Inteiro(s, ((indice + 1) << 8) | 255); // referência a símbolo já escrito
                return;
            }

            simbolos.Add(nome);
            Inteiro(s, 1);
            var bytes = Encoding.UTF8.GetBytes(nome);
            Inteiro(s, 9 | (8 << 12));
            Inteiro(s, bytes.Length);
            s.Write(bytes);
        }

        private static void Inteiro(MemoryStream s, int valor)
        {
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(bytes, valor);
            s.Write(bytes);
        }

    }
}
