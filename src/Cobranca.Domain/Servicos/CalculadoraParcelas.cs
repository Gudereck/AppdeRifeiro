using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Servicos;

public record ParcelaCalculada(int Numero, DateOnly Vencimento, decimal Valor);

/// <summary>
/// RN-22: valor de cada parcela truncado em 2 casas; a última recebe a diferença.
/// RN-23: vencimentos semanal (+7), quinzenal (+15) ou mensal (+1 mês, mesmo dia).
/// </summary>
public static class CalculadoraParcelas
{
    /// <summary>Suposição das dúvidas em aberto: até 12 parcelas.</summary>
    public const int MaximoParcelas = 12;

    public static IReadOnlyList<ParcelaCalculada> Calcular(
        decimal valorParcelado, int quantidade, FrequenciaParcelas frequencia, DateOnly primeiroVencimento)
    {
        if (valorParcelado <= 0)
            throw new RegraDeNegocioException("RN-19", "O valor parcelado deve ser maior que zero.");
        if (decimal.Round(valorParcelado, 2) != valorParcelado)
            throw new RegraDeNegocioException("RN-21", "O valor tem no máximo 2 casas decimais.");
        if (quantidade < 1 || quantidade > MaximoParcelas)
            throw new RegraDeNegocioException("RN-20", $"A quantidade de parcelas vai de 1 a {MaximoParcelas}.");

        var valorBase = Math.Truncate(valorParcelado / quantidade * 100m) / 100m;
        var valorUltima = valorParcelado - valorBase * (quantidade - 1);

        var parcelas = new List<ParcelaCalculada>(quantidade);
        for (var i = 0; i < quantidade; i++)
        {
            var valor = i == quantidade - 1 ? valorUltima : valorBase;
            parcelas.Add(new ParcelaCalculada(i + 1, Vencimento(primeiroVencimento, frequencia, i), valor));
        }
        return parcelas;
    }

    // Sempre a partir da 1ª parcela, para um dia 31 não "encolher" de mês em mês.
    private static DateOnly Vencimento(DateOnly primeiro, FrequenciaParcelas frequencia, int indice) =>
        frequencia switch
        {
            FrequenciaParcelas.Semanal => primeiro.AddDays(7 * indice),
            FrequenciaParcelas.Quinzenal => primeiro.AddDays(15 * indice),
            FrequenciaParcelas.Mensal => primeiro.AddMonths(indice),
            _ => throw new ArgumentOutOfRangeException(nameof(frequencia)),
        };
}
