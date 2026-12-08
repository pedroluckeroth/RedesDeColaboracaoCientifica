using AnaliseRedesColaboracao.ConsoleApp;
using AnaliseRedesColaboracao.Data;
using AnaliseRedesColaboracao.Web;

var rede = DadosExemplo.CriarRede();

//"dotnet run -- --web" abre interface grafica; sem argumento, abre menu de console
//opcao 11, tambem abre interface grafica

if(args.Contains("--web"))
{
    ServidorWeb.ExecutarInterativo(rede);
    return;
}

var menu = new MenuConsole(rede);
menu.Executar();
