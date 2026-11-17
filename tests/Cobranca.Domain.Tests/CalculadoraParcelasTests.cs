using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Servicos;

namespace Cobranca.Domain.Tests;

public class CalculadoraParcelasTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 16);

    // Os três casos da tabela da seção 5 do doc (RN-22).
    [Theory]
    [InlineData("100.00", 3, new[] { "33.33", "33.33", "33.34" })]
    [InlineData("200.00", 3, new[] { "66.66", "66.66", "66.68" })]
    [InlineData("50.00", 4, new[] { "12.50", "12.50", "12.50", "12.50" })]
    public void RN22_trunca_e_a_ultima_recebe_a_diferenca(string valor, int quantidade, string[] esperados)
    {
        var parcelas = CalculadoraParcelas.Calcular(decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture), quantidade, FrequenciaParcelas.Mensal, Hoje);

        Assert.Equal(esperados.Select(e => decimal.Parse(e, System.Globalization.CultureInfo.InvariantCulture)), parcelas.Select(p => p.Valor));
    }

    [Theory]
    [InlineData("0.01", 1)]
    [InlineData("99.99", 7)]
    [InlineData("1234.56", 12)]
    [InlineData("10.00", 3)]
    public void RN22_soma_fecha_exata(string valor, int quantidade)
    {
        var total = decimal.Parse(valor, System.Globalization.CultureInfo.InvariantCulture);
        var parcelas = CalculadoraParcelas.Calcular(total, quantidade, FrequenciaParcelas.Mensal, Hoje);

        Assert.Equal(total, parcelas.Sum(p => p.Valor));
        Assert.All(parcelas, p => Assert.Equal(decimal.Round(p.Valor, 2), p.Valor));
    }

    [Fact]
    public void RN23_semanal_soma_7_dias()
    {
        var p = CalculadoraParcelas.Calcular(30m, 3, FrequenciaParcelas.Semanal, Hoje);
        Assert.Equal([Hoje, Hoje.AddDays(7), Hoje.AddDays(14)], p.Select(x => x.Vencimento));
    }

    [Fact]
    public void RN23_quinzenal_soma_15_dias()
    {
        var p = CalculadoraParcelas.Calcular(30m, 3, FrequenciaParcelas.Quinzenal, Hoje);
        Assert.Equal([Hoje, Hoje.AddDays(15), Hoje.AddDays(30)], p.Select(x => x.Vencimento));
    }

    [Fact]
    public void RN23_mensal_dia_31_vai_para_o_ultimo_dia_e_volta_ao_31()
    {
        var p = CalculadoraParcelas.Calcular(30m, 3, FrequenciaParcelas.Mensal, new DateOnly(2027, 1, 31));
        Assert.Equal(
            [new DateOnly(2027, 1, 31), new DateOnly(2027, 2, 28), new DateOnly(2027, 3, 31)],
            p.Select(x => x.Vencimento));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Quantidade_fora_do_limite_e_recusada(int quantidade)
    {
        var ex = Assert.Throws<RegraDeNegocioException>(() =>
            CalculadoraParcelas.Calcular(100m, quantidade, FrequenciaParcelas.Mensal, Hoje));
        Assert.Equal("RN-20", ex.Regra);
    }
}
