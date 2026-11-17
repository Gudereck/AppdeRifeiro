using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Tests;

public class VendaTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 16);
    private readonly Loja _loja = new("Loja Teste");
    private readonly Guid _vendedorId = Guid.NewGuid();
    private readonly Cliente _cliente;
    private readonly Produto _panela;
    private readonly Produto _toalha;

    public VendaTests()
    {
        _loja.AlterarStatusAssinatura(StatusAssinatura.Ativa);
        _cliente = new Cliente(Guid.NewGuid(), _loja.Id, _vendedorId, "Maria", "11999990000", "Rua A, 10");
        _panela = new Produto(_loja.Id, "Panela", 80m, 5, _vendedorId);
        _toalha = new Produto(_loja.Id, "Toalha", 20m, 5, _vendedorId);
    }

    private Venda CriarVenda(decimal entrada = 0m, int parcelas = 3, params ItemNovo[] itens) =>
        Venda.Criar(Guid.NewGuid(), _loja, _cliente, _vendedorId, DateTime.UtcNow,
            itens.Length > 0 ? itens : [new ItemNovo(_panela, 1), new ItemNovo(_toalha, 1)],
            entrada, FrequenciaParcelas.Mensal, parcelas, Hoje);

    [Fact]
    public void RN18_RN19_total_e_valor_parcelado()
    {
        var venda = CriarVenda(entrada: 10m, parcelas: 3, new ItemNovo(_panela, 2), new ItemNovo(_toalha, 1));

        Assert.Equal(180m, venda.Total);
        Assert.Equal(170m, venda.ValorParcelado);
        Assert.Equal(170m, venda.Parcelas.Sum(p => p.Valor));
        Assert.Equal([56.66m, 56.66m, 56.68m], venda.Parcelas.Select(p => p.Valor));
    }

    [Fact]
    public void RN17_preco_fica_congelado_no_item()
    {
        var venda = CriarVenda();
        _panela.AlterarPreco(120m);

        Assert.Equal(80m, venda.Itens.First(i => i.ProdutoId == _panela.Id).PrecoUnitario);
        Assert.Equal(100m, venda.Total);
    }

    [Fact]
    public void RN17_venda_sem_itens_e_recusada()
    {
        var ex = Assert.Throws<RegraDeNegocioException>(() =>
            Venda.Criar(Guid.NewGuid(), _loja, _cliente, _vendedorId, DateTime.UtcNow, [], 0m, FrequenciaParcelas.Mensal, 1, Hoje));
        Assert.Equal("RN-17", ex.Regra);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100)]
    [InlineData(150)]
    public void RN19_entrada_invalida_e_recusada(decimal entrada)
    {
        var ex = Assert.Throws<RegraDeNegocioException>(() => CriarVenda(entrada));
        Assert.Equal("RN-19", ex.Regra);
    }

    [Fact]
    public void RN11_RN12_venda_baixa_estoque_e_pode_ficar_negativo()
    {
        CriarVenda(itens: new ItemNovo(_panela, 7));

        Assert.Equal(-2, _panela.Estoque);
        Assert.True(_panela.PrecisaReposicao);
    }

    [Theory]
    [InlineData(StatusAssinatura.Atrasada)]
    [InlineData(StatusAssinatura.Cancelada)]
    public void RN04_assinatura_sem_permissao_nao_cria_venda(StatusAssinatura status)
    {
        _loja.AlterarStatusAssinatura(status);
        var ex = Assert.Throws<RegraDeNegocioException>(() => CriarVenda());
        Assert.Equal("RN-04", ex.Regra);
    }
}
