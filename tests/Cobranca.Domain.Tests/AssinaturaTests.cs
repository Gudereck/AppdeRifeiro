using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Tests;

public class AssinaturaTests
{
    private static readonly DateOnly Inicio = new(2026, 10, 1);
    private readonly Assinatura _assinatura = new(Guid.NewGuid(), Guid.NewGuid(), Inicio, diasDeTeste: 14, diaVencimento: 5);

    [Fact]
    public void RN03_em_teste_ate_o_fim_do_periodo()
    {
        Assert.Equal(SituacaoAssinatura.EmTeste, _assinatura.Situacao(Inicio.AddDays(14)));
        Assert.Equal(SituacaoAssinatura.Ativa, _assinatura.Situacao(Inicio.AddDays(15)));
    }

    [Fact]
    public void RN03_atrasada_com_mensalidade_vencida_e_ativa_depois_de_pagar()
    {
        var novembro = _assinatura.GerarMensalidade(2026, 11, 149.90m);
        Assert.Equal(new DateOnly(2026, 11, 5), novembro.Vencimento);

        Assert.Equal(SituacaoAssinatura.Ativa, _assinatura.Situacao(new DateOnly(2026, 11, 5)));
        Assert.Equal(SituacaoAssinatura.Atrasada, _assinatura.Situacao(new DateOnly(2026, 11, 6)));
        Assert.False(Assinatura.PermiteVendas(SituacaoAssinatura.Atrasada)); // RN-04

        novembro.RegistrarPagamento(new DateOnly(2026, 11, 10));
        Assert.Equal(SituacaoAssinatura.Ativa, _assinatura.Situacao(new DateOnly(2026, 11, 10)));
    }

    [Fact]
    public void RN05_cancelada_nao_faz_login()
    {
        _assinatura.Cancelar(DateTime.UtcNow);

        Assert.Equal(SituacaoAssinatura.Cancelada, _assinatura.Situacao(Inicio.AddDays(1)));
        Assert.False(Assinatura.PermiteLogin(SituacaoAssinatura.Cancelada));
    }

    [Fact]
    public void Mensalidade_do_mesmo_mes_nao_e_gerada_duas_vezes()
    {
        _assinatura.GerarMensalidade(2026, 11, 149.90m);
        Assert.Throws<RegraDeNegocioException>(() => _assinatura.GerarMensalidade(2026, 11, 149.90m));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    public void Dia_de_vencimento_existe_em_todo_mes(int dia)
    {
        Assert.Throws<RegraDeNegocioException>(() => new Assinatura(Guid.NewGuid(), Guid.NewGuid(), Inicio, 0, dia));
    }

    [Theory]
    [InlineData(2.01)]
    [InlineData(-1)]
    public void RN30_multa_vai_de_0_a_2_por_cento(decimal multa)
    {
        var loja = new Loja("X", "12345678000190", "São Paulo", "SP", DateTime.UtcNow);
        var ex = Assert.Throws<RegraDeNegocioException>(() => loja.ConfigurarMultaEJuros(true, multa, 1m));
        Assert.Equal("RN-30", ex.Regra);
    }
}
