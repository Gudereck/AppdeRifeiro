using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Domain.Servicos;

namespace Cobranca.Domain.Tests;

public class VendaTests
{
    private readonly Cenario _c = new();

    [Fact]
    public void RN18_RN19_total_e_valor_parcelado()
    {
        var venda = _c.Vender(entrada: 10m, itens: [new ItemNovo(_c.Panela, 2), new ItemNovo(_c.Toalha, 1)]);

        Assert.Equal(180m, venda.Total);
        Assert.Equal(170m, venda.ValorParcelado);
        Assert.Equal([56.66m, 56.66m, 56.68m], venda.Parcelas.Select(p => p.Valor));
    }

    [Fact]
    public void RN17_preco_fica_congelado_no_item()
    {
        var venda = _c.Vender();
        _c.Panela.AlterarPreco(120m);

        Assert.Equal(80m, venda.Itens.First(i => i.VariacaoId == _c.Panela.Padrao!.Id).PrecoUnitario);
        Assert.Equal(100m, venda.Total);
    }

    [Fact]
    public void Mesmo_produto_duas_vezes_vira_um_item_so()
    {
        var venda = _c.Vender(itens: [new ItemNovo(_c.Panela, 1), new ItemNovo(_c.Panela, 2)]);

        var item = Assert.Single(venda.Itens);
        Assert.Equal(3, item.Quantidade);
    }

    [Fact]
    public void RN17_venda_sem_itens_e_recusada()
    {
        var ex = Assert.Throws<RegraDeNegocioException>(() =>
            Venda.Criar(Guid.NewGuid(), SituacaoAssinatura.Ativa, _c.Cliente, _c.Vendedor.Id, DateTime.UtcNow, [], 0m,
                FrequenciaParcelas.Mensal, 1, Cenario.Hoje));
        Assert.Equal("RN-17", ex.Regra);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100)]
    [InlineData(150)]
    public void RN19_entrada_invalida_e_recusada(decimal entrada)
    {
        var ex = Assert.Throws<RegraDeNegocioException>(() => _c.Vender(entrada));
        Assert.Equal("RN-19", ex.Regra);
    }

    [Theory]
    [InlineData(SituacaoAssinatura.Atrasada)]
    [InlineData(SituacaoAssinatura.Cancelada)]
    public void RN04_assinatura_sem_permissao_nao_cria_venda(SituacaoAssinatura situacao)
    {
        var ex = Assert.Throws<RegraDeNegocioException>(() => _c.Vender(situacao: situacao));
        Assert.Equal("RN-04", ex.Regra);
    }

    [Fact]
    public void RN13_produto_fora_do_catalogo_nao_e_vendido()
    {
        _c.Toalha.Desativar();
        var ex = Assert.Throws<RegraDeNegocioException>(() => _c.Vender());
        Assert.Equal("RN-13", ex.Regra);
    }

    [Fact]
    public void RN02_produto_de_outra_loja_e_recusado()
    {
        var deOutraLoja = new Produto(Guid.NewGuid(), "Intruso", 10m, Guid.NewGuid());
        var ex = Assert.Throws<RegraDeNegocioException>(() => _c.Vender(itens: [new ItemNovo(deOutraLoja, 1)]));
        Assert.Equal("RN-02", ex.Regra);
    }

    [Fact]
    public void RN11_RN12_venda_gera_saida_e_estoque_pode_ficar_negativo()
    {
        var movimentos = new List<MovimentoEstoque> { MovimentoEstoque.Entrada(_c.Panela.Padrao!, _c.Carro, 5, _c.Vendedor.Id) };
        var venda = _c.Vender(itens: [new ItemNovo(_c.Panela, 7)]);
        movimentos.AddRange(venda.GerarSaidasDeEstoque(_c.Carro));

        var saida = Assert.Single(movimentos, m => m.Tipo == TipoMovimentoEstoque.Venda);
        Assert.Equal(venda.Itens[0].Id, saida.ItemVendaId);
        Assert.Equal(-2, Estoque.Saldo(movimentos, _c.Panela.Padrao!.Id, _c.Carro.Id));
        Assert.True(Estoque.PrecisaReposicao(movimentos, _c.Panela.Padrao!.Id, _c.Carro.Id));
    }
}
