using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Tests;

public class ParcelaTests
{
    private static readonly DateOnly Vencimento = new(2026, 11, 16);
    private readonly Guid _vendedorId = Guid.NewGuid();
    private readonly Venda _venda;

    public ParcelaTests()
    {
        var loja = new Loja("Loja Teste");
        var cliente = new Cliente(Guid.NewGuid(), loja.Id, _vendedorId, "João", "11988887777", "Rua B, 20");
        var produto = new Produto(loja.Id, "Jogo de lençol", 100m, 10, _vendedorId);
        _venda = Venda.Criar(Guid.NewGuid(), loja, cliente, _vendedorId, DateTime.UtcNow,
            [new ItemNovo(produto, 1)], 0m, FrequenciaParcelas.Mensal, 2, Vencimento);
    }

    private Pagamento Pagar(Parcela p, decimal valor) =>
        p.RegistrarPagamento(Guid.NewGuid(), valor, DateTime.UtcNow, _vendedorId);

    [Fact]
    public void RN27_status_aberta_parcial_paga()
    {
        var parcela = _venda.Parcelas[0];
        Assert.Equal(StatusParcela.Aberta, parcela.Status);

        Pagar(parcela, 20m);
        Assert.Equal(StatusParcela.Parcial, parcela.Status);
        Assert.Equal(30m, parcela.Saldo);

        Pagar(parcela, 30m);
        Assert.Equal(StatusParcela.Paga, parcela.Status);
        Assert.Equal(0m, parcela.Saldo);
    }

    [Fact]
    public void RN24_venda_fica_quitada_quando_todas_estao_pagas()
    {
        Pagar(_venda.Parcelas[0], 50m);
        Assert.Equal(StatusVenda.Ativa, _venda.Status);

        Pagar(_venda.Parcelas[1], 50m);
        Assert.Equal(StatusVenda.Quitada, _venda.Status);
    }

    [Fact]
    public void RN28_atrasada_so_depois_do_vencimento_e_com_saldo()
    {
        var parcela = _venda.Parcelas[0];

        Assert.False(parcela.EstaAtrasada(Vencimento));
        Assert.True(parcela.EstaAtrasada(Vencimento.AddDays(1)));
        Assert.Equal(5, parcela.DiasDeAtraso(Vencimento.AddDays(5)));

        Pagar(parcela, 50m);
        Assert.False(parcela.EstaAtrasada(Vencimento.AddDays(5)));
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
