namespace AnaliseRedesColaboracao.Data;

/// <summary>
/// Origem e descrição de uma base de publicações, mostradas na interface e no relatório.
/// </summary>
/// <param name="Nome">Nome da base, ex.: "MADStat".</param>
/// <param name="Url">Onde a base original pode ser obtida.</param>
/// <param name="Citacao">Como citar a base (referência bibliográfica).</param>
/// <param name="Recorte">Critério de seleção aplicado (periódicos, período etc.).</param>
/// <param name="RotuloArea">O que a coluna "área" representa nesta base (ex.: "Periódico", "Área").</param>
public sealed record FonteDados(
    string Nome,
    string? Url = null,
    string? Citacao = null,
    string? Recorte = null,
    string RotuloArea = "Área");
