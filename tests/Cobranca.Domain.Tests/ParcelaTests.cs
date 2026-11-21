using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Tests;

public class ParcelaTests
{
    private readonly Cenario _c = new();
    private readonly Venda _venda;

    public ParcelaTests()
    {
        // R$ 100 em 2x de R$ 50, primeira vencendo em Cenario.Hoje
        _venda = _c.Vender(parcelas: 2, itens: [new ItemNovo(_c.Panela, 1), new ItemNovo(_c.Toalha, 1)]);
    }

    private Pagamento Pagar(Parcela p, decimal valor, FormaPagamento forma = FormaPagamento.Dinheiro) =>
        p.RegistrarPagamento(Guid.NewGuid(), valor, forma, DateTime.UtcNow, _c.Vendedor.Id);

    [Fact]
    public void Pagamento_dividido_em_dinheiro_e_pix()
    {
        var parcela = _venda.Parcelas[0];
        Pagar(parcela, 30m, FormaPagamento.Dinheiro);
        Pagar(parcela, 20m, FormaPagamento.Pix);

        Assert.Equal(StatusParcela.Paga, parcela.Status);
        Assert.Equal([FormaPagamento.Dinheiro, FormaPagamento.Pix], parcela.Pagamentos.Select(p => p.Forma));
    }

    [Fact]
    public void Desconto_abate_o_saldo_sem_contar_como_recebido()
    {
        var parcela = _venda.Parcelas[0];
        Pagar(parcela, 40m);
        parcela.ConcederDesconto(10m, "Cliente fiel", DateTime.UtcNow, _c.Vendedor.Id);

        Assert.Equal(40m, parcela.ValorPago);
        Assert.Equal(0m, parcela.Saldo);
        Assert.Equal(StatusParcela.Paga, parcela.Status);
        Assert.Throws<RegraDeNegocioException>(() => _venda.Parcelas[1].ConcederDesconto(50.01m, "x", DateTime.UtcNow, _c.Vendedor.Id));
    }

    [Fact]
    public void Perda_tira_da_cobranca_e_pode_ser_desfeita()
    {
        var parcela = _venda.Parcelas[0];
        parcela.RegistrarPerda(DateTime.UtcNow, _c.Vendedor.Id);

        Assert.Equal(StatusParcela.Perdida, parcela.Status);
        Assert.False(parcela.EstaAtrasada(parcela.Vencimento.AddDays(30)));
        Assert.Throws<RegraDeNegocioException>(() => Pagar(parcela, 10m));

        parcela.DesfazerPerda();
        Assert.True(parcela.EstaAtrasada(parcela.Vencimento.AddDays(30)));
        Pagar(parcela, 10m);
        Assert.Equal(StatusParcela.Parcial, parcela.Status);
    }

    [Fact]
    public void RN26_RN27_valor_pago_vem_da_soma_dos_pagamentos()
    {
        var parcela = _venda.Parcelas[0];
        Assert.Equal(StatusParcela.Aberta, parcela.Status);

        Pagar(parcela, 20m);
        Assert.Equal(20m, parcela.ValorPago);
        Assert.Equal(StatusParcela.Parcial, parcela.Status);

        Pagar(parcela, 30m);
        Assert.Equal(50m, parcela.ValorPago);
        Assert.Equal(0m, parcela.Saldo);
        Assert.Equal(StatusParcela.Paga, parcela.Status);
    }

    [Fact]
    public void RN24_venda_fica_quitada_quando_todas_estao_pagas()
    {
        Pagar(_venda.Parcelas[0], 50m);
        Assert.Equal(SituacaoVenda.Ativa, _venda.Situacao);

        Pagar(_venda.Parcelas[1], 50m);
        Assert.Equal(SituacaoVenda.Quitada, _venda.Situacao);
    }

    [Fact]
    public void RN28_atrasada_so_depois_do_vencimento_e_com_saldo()
    {
        var parcela = _venda.Parcelas[0];
        var venc = parcela.Vencimento;

        Assert.False(parcela.EstaAtrasada(venc));
        Assert.True(parcela.EstaAtrasada(venc.AddDays(1)));
        Assert.Equal(5, parcela.DiasDeAtraso(venc.AddDays(5)));

        Pagar(parcela, 50m);
        Assert.False(parcela.EstaAtrasada(venc.AddDays(5)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void RN25_pagamento_deve_ser_positivo(decimal valor)
    {
        var ex = Assert.Throws<RegraDeNegocioException>(() => Pagar(_venda.Parcelas[0], valor));
        Assert.Equal("RN-25", ex.Regra);
    }

    [Fact]
    public void Pagamento_acima_do_saldo_e_recusado_por_enquanto()
    {
        var ex = Assert.Throws<RegraDeNegocioException>(() => Pagar(_venda.Parcelas[0], 50.01m));
        Assert.Equal("RN-26", ex.Regra);
    }
}
