using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Domain.Servicos;

namespace Cobranca.Domain.Tests;

/// <summary>Produto com cor e tamanho: o estoque e a venda são por variação.</summary>
public class VariacaoTests
{
    private readonly Cenario _c = new();

    private Produto Edredom(out Variacao azulQueen, out Variacao begeQueen, out Variacao azulCasal)
    {
        var p = new Produto(_c.Loja.Id, "Edredom", 200m, _c.Vendedor.Id);
        azulQueen = p.AdicionarVariacao("Azul", "Queen");
        begeQueen = p.AdicionarVariacao("Bege", "Queen");
        azulCasal = p.AdicionarVariacao("Azul", "Casal", preco: 180m);
        return p;
    }

    [Fact]
    public void Produto_novo_nasce_com_a_variacao_padrao()
    {
        var p = new Produto(_c.Loja.Id, "Panela", 80m, _c.Vendedor.Id);

        var padrao = Assert.Single(p.Variacoes);
        Assert.True(padrao.EhPadrao);
        Assert.Same(padrao, p.Padrao);
        Assert.Equal(80m, padrao.Preco);
        Assert.Equal("Panela", padrao.NomeCompleto);
        Assert.Equal(p.Id, padrao.ProdutoId);
        Assert.Equal(p.LojaId, padrao.LojaId);
    }

    [Fact]
    public void Primeira_cor_transforma_a_padrao_para_o_estoque_existente_continuar_valendo()
    {
        var p = new Produto(_c.Loja.Id, "Toalha", 30m, _c.Vendedor.Id);
        var idDaPadrao = p.Padrao!.Id;

        var azul = p.AdicionarVariacao("Azul", null);

        Assert.Equal(idDaPadrao, azul.Id);
        Assert.Null(p.Padrao);
        Assert.Equal("Toalha (Azul)", azul.NomeCompleto);

        var verde = p.AdicionarVariacao("Verde", null);
        Assert.NotEqual(azul.Id, verde.Id);
        Assert.Equal(2, p.Variacoes.Count);
    }

    [Fact]
    public void Mesma_cor_e_tamanho_duas_vezes_e_recusada_sem_diferenciar_maiusculas()
    {
        Edredom(out _, out _, out _);
        var p = new Produto(_c.Loja.Id, "Lençol", 100m, _c.Vendedor.Id);
        p.AdicionarVariacao("Branco", "King");

        var ex = Assert.Throws<RegraDeNegocioException>(() => p.AdicionarVariacao(" branco ", "KING"));
        Assert.Equal("RN-09", ex.Regra);
    }

    [Fact]
    public void Variacao_precisa_de_cor_ou_tamanho()
    {
        var p = Edredom(out var azulQueen, out _, out _);

        Assert.Throws<RegraDeNegocioException>(() => p.AdicionarVariacao(" ", null));
        Assert.Throws<RegraDeNegocioException>(() => azulQueen.Alterar(null, null));
    }

    [Fact]
    public void Preco_proprio_vale_so_para_a_variacao_e_fica_congelado_na_venda()
    {
        var p = Edredom(out var azulQueen, out _, out var azulCasal);
        Assert.Equal(200m, azulQueen.Preco);
        Assert.Equal(180m, azulCasal.Preco);
        Assert.Throws<RegraDeNegocioException>(() => p.AdicionarVariacao("Rosa", "Solteiro", preco: 10.555m));

        var venda = _c.Vender(itens: [new ItemNovo(azulQueen, 1), new ItemNovo(azulCasal, 2)], parcelas: 1);
        p.AlterarPreco(250m);

        Assert.Equal(200m, venda.Itens.Single(i => i.VariacaoId == azulQueen.Id).PrecoUnitario);
        Assert.Equal(180m, venda.Itens.Single(i => i.VariacaoId == azulCasal.Id).PrecoUnitario);
        Assert.Equal(560m, venda.Total);
        Assert.Equal(250m, azulQueen.Preco); // vendas novas já saem com o preço novo
    }

    [Fact]
    public void Cores_diferentes_viram_itens_diferentes_e_a_mesma_cor_e_somada()
    {
        Edredom(out var azulQueen, out var begeQueen, out _);

        var venda = _c.Vender(itens: [new ItemNovo(azulQueen, 1), new ItemNovo(begeQueen, 1), new ItemNovo(azulQueen, 2)], parcelas: 1);

        Assert.Equal(2, venda.Itens.Count);
        Assert.Equal(3, venda.Itens.Single(i => i.VariacaoId == azulQueen.Id).Quantidade);
    }

    [Fact]
    public void Produto_com_cores_exige_escolher_a_variacao()
    {
        var p = Edredom(out _, out _, out _);

        var ex = Assert.Throws<RegraDeNegocioException>(() => new ItemNovo(p, 1));
        Assert.Equal("RN-17", ex.Regra);
    }

    [Fact]
    public void Variacao_desativada_ou_produto_desativado_nao_vende()
    {
        var p = Edredom(out var azulQueen, out var begeQueen, out _);

        begeQueen.Desativar();
        Assert.Throws<RegraDeNegocioException>(() => _c.Vender(itens: [new ItemNovo(begeQueen, 1)]));

        p.Desativar();
        Assert.Throws<RegraDeNegocioException>(() => _c.Vender(itens: [new ItemNovo(azulQueen, 1)]));
    }

    [Fact]
    public void Estoque_e_por_variacao_e_o_produto_soma_todas()
    {
        var p = Edredom(out var azulQueen, out var begeQueen, out var azulCasal);
        var movimentos = new List<MovimentoEstoque>
        {
            MovimentoEstoque.Entrada(azulQueen, _c.Carro, 3, _c.Vendedor.Id),
            MovimentoEstoque.Entrada(begeQueen, _c.Carro, 2, _c.Vendedor.Id),
            MovimentoEstoque.Entrada(azulCasal, _c.Carro, 1, _c.Vendedor.Id),
        };

        var venda = _c.Vender(itens: [new ItemNovo(azulQueen, 2)], parcelas: 1);
        movimentos.AddRange(venda.GerarSaidasDeEstoque(_c.Carro));

        Assert.Equal(1, Estoque.Saldo(movimentos, azulQueen.Id, _c.Carro.Id));
        Assert.Equal(2, Estoque.Saldo(movimentos, begeQueen.Id, _c.Carro.Id));
        Assert.Equal(4, Estoque.SaldoDoProduto(movimentos, p, _c.Carro.Id));
    }

    [Fact]
    public void Troca_por_outra_cor_registra_a_variacao_nova_e_o_preco_dela()
    {
        Edredom(out var azulQueen, out _, out var azulCasal);
        var venda = _c.Vender(itens: [new ItemNovo(azulQueen, 1)], parcelas: 1);
        var item = venda.Itens.Single();

        var troca = new Ocorrencia(item, TipoOcorrencia.TrocaOutroProduto, 1, false, "Queria casal", Cenario.Agora,
            _c.Vendedor.Id, variacaoNova: azulCasal);

        Assert.Equal(azulCasal.Id, troca.VariacaoNovaId);
        Assert.Equal(180m, troca.PrecoNovo);
        var saida = MovimentoEstoque.SaidaPorTroca(troca, azulCasal.Id, 1, _c.Carro, _c.Vendedor.Id);
        Assert.Equal(azulCasal.Id, saida.VariacaoId);
    }

    [Fact]
    public void Troca_pela_mesma_variacao_como_outro_produto_e_recusada()
    {
        Edredom(out var azulQueen, out _, out _);
        var item = _c.Vender(itens: [new ItemNovo(azulQueen, 1)], parcelas: 1).Itens.Single();

        var ex = Assert.Throws<RegraDeNegocioException>(() => new Ocorrencia(item, TipoOcorrencia.TrocaOutroProduto, 1, false,
            "x", Cenario.Agora, _c.Vendedor.Id, variacaoNova: azulQueen));
        Assert.Equal("RN-50", ex.Regra);
    }

    [Fact]
    public void Acerto_devolve_ao_estoque_a_mesma_cor_que_saiu()
    {
        Edredom(out var azulQueen, out _, out _);
        var venda = _c.Consignar(new ItemNovo(azulQueen, 3));
        var item = venda.Itens.Single();

        var acerto = venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id, [new ResultadoItemAcerto(item, 1)]);
        var retorno = Assert.Single(acerto.GerarRetornos(_c.Carro));

        Assert.Equal(azulQueen.Id, retorno.VariacaoId);
        Assert.Equal(2, retorno.Quantidade);
    }
}
