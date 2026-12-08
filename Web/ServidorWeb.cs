using AnaliseRedesColaboracao.Data;
using AnaliseRedesColaboracao.Graph;
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace AnaliseRedesColaboracao.Web
{
    /// <summary>
    /// Servidor HTTP local, só para esta máquina (localhost), que entrega a interface gráfica
    /// (uma página HTML embutida no executável) e os dados da rede em JSON.
    /// Usa apenas HttpListener, que já vem no .NET: não há pacotes extras.
    /// </summary>

    public sealed class ServidorWeb : IDisposable
    {
        public sealed record CadastroRequest(string? Titulo, int Ano, string? Area, List<string>? Autores);

        private readonly RedeCoautoria _rede;
        private readonly FonteDados? _fonte;
        private readonly HttpListener _listener;
        private readonly object _trava = new();
        private readonly Dictionary<string, string> _cacheDeRedes = []; // JSON por período; limpo a cada publicação cadastrada
        private readonly int _porta;

        public string Url => $"http://localhost:{_porta}/";

        private ServidorWeb(RedeCoautoria rede, FonteDados? fonte, HttpListener listener, int porta)
        {
            _rede = rede;
            _fonte = fonte;
            _listener = listener;
            _porta = porta;
        }

        /// <summary>Procura uma porta livre a partir de <paramref name="portaInicial"/> e começa a atender.</summary>
        public static ServidorWeb Iniciar(RedeCoautoria rede, FonteDados? fonte = null, int portaInicial = 5080)
        {
            ArgumentNullException.ThrowIfNull(rede);

            for (var porta = portaInicial; porta < portaInicial + 20; porta++)
            {
                var listener = new HttpListener();
                listener.Prefixes.Add($"http://localhost:{porta}/");

                try
                {
                    listener.Start();
                }
                catch (HttpListenerException)
                {
                    listener.Close();
                    continue;
                }

                var servidor = new ServidorWeb(rede, fonte, listener, porta);
                _ = Task.Run(servidor.AtenderAsync);
                return servidor;
            }

            throw new InvalidOperationException($"Nenhuma porta livre entre {portaInicial} e {portaInicial + 19}.");
        }

        /// <summary>
        /// Abre a interface no navegador e espera ENTER para encerrar. Usado pelo menu e por --web.
        /// </summary>
        public static void ExecutarInterativo(RedeCoautoria rede, FonteDados? fonte = null)
        {
            using var servidor = Iniciar(rede, fonte);
            Console.WriteLine($"Interface gráfica disponível em {servidor.Url}");

            try
            {
                Process.Start(new ProcessStartInfo(servidor.Url) { UseShellExecute = true });
            }
            catch (Exception)
            {
                Console.WriteLine("Não foi possível abrir o navegador automaticamente; abra o endereço acima.");
            }

            Console.WriteLine("Pressione ENTER para encerrar o servidor e voltar...");
            Console.ReadLine();
        }

        public void Dispose()
        {
            if (_listener.IsListening)
                _listener.Stop();

            _listener.Close();
        }

        private async Task AtenderAsync()
        {
            while (_listener.IsListening)
            {
                HttpListenerContext contexto;
                try
                {
                    contexto = await _listener.GetContextAsync();
                }
                catch (Exception)
                {
                    break; // listener encerrado
                }

                try
                {
                    Tratar(contexto);
                }
                catch (Exception)
                {
                    Responder(contexto, 500, "application/json; charset=utf-8", Serializar(new { erro = "Erro interno no servidor." }));
                }
            }
        }

        private void Tratar(HttpListenerContext contexto)
        {
            var requisicao = contexto.Request;

            // Proteção contra páginas de outros sites falando com este servidor (DNS rebinding).
            var host = requisicao.UserHostName ?? "";
            if (!host.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)
                && !host.StartsWith("127.0.0.1", StringComparison.Ordinal))
            {
                Responder(contexto, 403, "application/json; charset=utf-8", Serializar(new { erro = "Host não permitido." }));
                return;
            }

            var caminho = requisicao.Url?.AbsolutePath ?? "/";
            var metodo = requisicao.HttpMethod.ToUpperInvariant();

            try
            {
                switch (metodo, caminho)
                {
                    case ("GET", "/" or "/index.html"):
                        Responder(contexto, 200, "text/html; charset=utf-8", LerPagina());
                        break;

                    case ("GET", "/api/rede"):
                        lock (_trava)
                        {
                            var de = LerAno(requisicao, "de");
                            var ate = LerAno(requisicao, "ate");
                            var chave = $"{de}|{ate}";
                            if (!_cacheDeRedes.TryGetValue(chave, out var json))
                            {
                                json = Serializar(ApiRede.MontarRede(_rede, de, ate, _fonte));
                                _cacheDeRedes[chave] = json;
                            }

                            Responder(contexto, 200, "application/json; charset=utf-8", json);
                        }
                        break;

                    case ("GET", "/api/caminho"):
                        lock (_trava)
                        {
                            var dto = ApiRede.MontarCaminho(
                                _rede,
                                requisicao.QueryString["origem"] ?? "",
                                requisicao.QueryString["destino"] ?? "",
                                LerAno(requisicao, "de"),
                                LerAno(requisicao, "ate"));
                            Responder(contexto, 200, "application/json; charset=utf-8", Serializar(dto));
                        }
                        break;

                    case ("POST", "/api/publicacoes"):
                        CadastrarPublicacao(contexto);
                        break;

                    default:
                        Responder(contexto, 404, "application/json; charset=utf-8", Serializar(new { erro = "Rota não encontrada." }));
                        break;
                }
            }
            catch (Exception excecao) when (excecao is ArgumentException or InvalidOperationException or JsonException)
            {
                Responder(contexto, 400, "application/json; charset=utf-8", Serializar(new { erro = LimparMensagem(excecao) }));
            }
        }

        private void CadastrarPublicacao(HttpListenerContext contexto)
        {
            var requisicao = contexto.Request;

            // Exigir JSON impede que uma página qualquer faça um POST "simples" para cá.
            if (requisicao.ContentType is null
                || !requisicao.ContentType.StartsWith("application/json", StringComparison.OrdinalIgnoreCase))
            {
                Responder(contexto, 415, "application/json; charset=utf-8", Serializar(new { erro = "Envie o corpo como application/json." }));
                return;
            }

            using var leitor = new StreamReader(requisicao.InputStream, Encoding.UTF8);
            var corpo = leitor.ReadToEnd();
            var dados = JsonSerializer.Deserialize<CadastroRequest>(corpo, ApiRede.Json)
                ?? throw new ArgumentException("Corpo da requisição vazio.");

            lock (_trava)
            {
                var quantidade = ApiRede.CadastrarPublicacao(_rede, dados.Titulo, dados.Ano, dados.Area, dados.Autores);
                _cacheDeRedes.Clear();
                Responder(contexto, 201, "application/json; charset=utf-8", Serializar(new { autores = quantidade }));
            }
        }

        private static int? LerAno(HttpListenerRequest requisicao, string nome)
        {
            var texto = requisicao.QueryString[nome];
            if (string.IsNullOrWhiteSpace(texto))
                return null;

            return int.TryParse(texto, out var ano)
                ? ano
                : throw new ArgumentException($"O parâmetro '{nome}' precisa ser um ano numérico.");
        }

        private static string LerPagina()
        {
            using var fluxo = Assembly.GetExecutingAssembly().GetManifestResourceStream("index.html")
                ?? throw new InvalidOperationException("A página index.html não foi embutida no executável.");
            using var leitor = new StreamReader(fluxo, Encoding.UTF8);
            return leitor.ReadToEnd();
        }

        private static string Serializar<T>(T objeto) => JsonSerializer.Serialize(objeto, ApiRede.Json);

        // Mensagens de ArgumentException terminam com " (Parameter 'x')" e, às vezes, uma linha
        // "Actual value was ...". Para o usuário, só interessa a primeira frase.
        private static string LimparMensagem(Exception excecao)
        {
            var primeiraLinha = excecao.Message.Split('\n')[0].Trim();
            return System.Text.RegularExpressions.Regex.Replace(primeiraLinha, @"\s*\(Parameter '[^']*'\)$", "");
        }

        private static void Responder(HttpListenerContext contexto, int status, string tipo, string corpo)
        {
            var bytes = Encoding.UTF8.GetBytes(corpo);
            var resposta = contexto.Response;
            resposta.StatusCode = status;
            resposta.ContentType = tipo;
            resposta.ContentLength64 = bytes.Length;
            resposta.Headers["Cache-Control"] = "no-store";
            resposta.OutputStream.Write(bytes, 0, bytes.Length);
            resposta.Close();
        }

    }
}
