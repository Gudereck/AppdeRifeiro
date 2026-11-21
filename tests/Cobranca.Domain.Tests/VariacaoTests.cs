using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Domain.Servicos;

namespace Cobranca.Domain.Tests;

/// <summary>Produto com variações de cor, tamanho e voltagem, cada uma com o próprio preço e estoque.</summary>
public class VariacaoTests
{
    private readonly Cenario _c = new();

    private Produto JogoDeCama(out Variacao azulCasal, out Variacao azulQueen)
    {
        var p = new Produto(_c.Loja.Id, "Jogo de cama", 150m, _c.Vendedor.Id);
        var padrao = p.VariacaoUnica;
        padrao.Alterar(p, "Azul", "Casal", null, 150m); // a primeira variação nasce da padrão
        azulCasal = padrao;
        azulQueen = p.AdicionarVariacao("azul", "Queen", "", 189.90m);
        return p;
    }

    [Fact]
    public void Produto_novo_tem_uma_variacao_padrao_com_o_preco()
    {
        var p = new Produto(_c.Loja.Id, "Panela", 80m, _c.Vendedor.Id);

        var v = Assert.Single(p.Variacoes);
        Assert.True(v.EhPadrao);
        Assert.Equal("", v.Descricao);
        Assert.Equal(80m, v.Preco);
    }

    [Fact]
    public void Cada_variacao_tem_o_proprio_preco_e_a_venda_guarda_o_preco_dela()
    {
        var p = JogoDeCama(out var casal, out var queen);

        var venda = _c.Vender(itens: [new ItemNovo(p, casal, 1), new ItemNovo(p, queen, 2)], parcelas: 1);

        Assert.Equal(150m + 2 * 189.90m, venda.Total);
        Assert.Equal(150m, p.PrecoAPartirDe);
        Assert.Equal("azul · Queen", queen.Descricao);
    }

    [Fact]
    public void Estoque_e_contado_por_variacao()
    {
        var p = JogoDeCama(out var casal, out var queen);
        var movimentos = new List<MovimentoEstoque> { MovimentoEstoque.Entrada(casal, 5, _c.Vendedor.Id), MovimentoEstoque.Entrada(queen, 2, _c.Vendedor.Id) };

        var venda = _c.Vender(itens: [new ItemNovo(p, queen, 1)], parcelas: 1);
        movimentos.AddRange(venda.GerarSaidasDeEstoque());

        Assert.Equal(5, Estoque.SaldoDaVariacao(movimentos, casal.Id));
        Assert.Equal(1, Estoque.SaldoDaVariacao(movimentos, queen.Id));
        Assert.Equal(6, Estoque.Saldo(movimentos, p.Id)); // o produto soma as variações
    }

    [Fact]
    public void Nao_repete_a_mesma_combinacao_mesmo_com_maiusculas_diferentes()
    {
        var p = JogoDeCama(out _, out _);

        var ex = Assert.Throws<RegraDeNegocioException>(() => p.AdicionarVariacao("AZUL", "queen", null, 200m));
        Assert.Equal("RN-09", ex.Regra);
    }

    [Fact]
    public void Voltagem_escrita_de_jeitos_diferentes_vira_a_mesma()
    {
        var p = new Produto(_c.Loja.Id, "Liquidificador", 150m, _c.Vendedor.Id);
        p.VariacaoUnica.Alterar(p, null, null, "110v", 150m);

        Assert.Equal("110V", p.Variacoes[0].Voltagem);
        Assert.Throws<RegraDeNegocioException>(() => p.AdicionarVariacao(null, null, "110 V", 150m));
        Assert.Equal("220V", p.AdicionarVariacao(null, null, "220 v", 159.90m).Voltagem);
    }

    [Fact]
    public void Produto_com_varias_variacoes_exige_escolher_uma()
    {
        var p = JogoDeCama(out _, out _);

        Assert.Throws<RegraDeNegocioException>(() => new ItemNovo(p, 1));
        Assert.Throws<RegraDeNegocioException>(() => p.AlterarPreco(10m));
    }

    [Fact]
    public void Variacao_desativada_nao_pode_ser_vendida()
    {
        var p = JogoDeCama(out _, out var queen);
        queen.Desativar();

        var ex = Assert.Throws<RegraDeNegocioException>(() => _c.Vender(itens: [new ItemNovo(p, queen, 1)], parcelas: 1));
        Assert.Equal("RN-13", ex.Regra);
    }

    [Fact]
    public void Variacao_de_outro_produto_e_recusada()
    {
        var cama = JogoDeCama(out _, out var queen);

        var ex = Assert.Throws<RegraDeNegocioException>(() => _c.Vender(itens: [new ItemNovo(_c.Panela, queen, 1)], parcelas: 1));
        Assert.Equal("RN-02", ex.Regra);
    }
}
