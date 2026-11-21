using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Domain.Servicos;

namespace Cobranca.Domain.Tests;

public class EstoqueEOcorrenciaTests
{
    private readonly Cenario _c = new();

    [Fact]
    public void Transferencia_do_deposito_para_o_carro()
    {
        var movimentos = new List<MovimentoEstoque> { MovimentoEstoque.Entrada(_c.Panela.Padrao!, _c.Deposito, 10, _c.Vendedor.Id) };
        var t = new Transferencia(_c.Deposito, _c.Carro, DateTime.UtcNow, _c.Vendedor.Id);
        var (saida, entrada) = t.Mover(_c.Panela.Padrao!, 4);
        movimentos.AddRange([saida, entrada]);

        Assert.Equal(6, Estoque.Saldo(movimentos, _c.Panela.Padrao!.Id, _c.Deposito.Id));
        Assert.Equal(4, Estoque.Saldo(movimentos, _c.Panela.Padrao!.Id, _c.Carro.Id));
        Assert.Equal(10, Estoque.Saldo(movimentos, _c.Panela.Padrao!.Id, [_c.Deposito, _c.Carro]));
        Assert.All(movimentos.Skip(1), m => Assert.Equal(t.Id, m.TransferenciaId));
    }

    [Fact]
    public void Transferencia_para_o_mesmo_local_e_recusada()
    {
        Assert.Throws<RegraDeNegocioException>(() => new Transferencia(_c.Carro, _c.Carro, DateTime.UtcNow, _c.Vendedor.Id));
    }

    [Fact]
    public void So_vendedor_tem_estoque_proprio()
    {
        var dono = new Usuario(_c.Loja.Id, "Dono", "d@teste.com", "h", PerfilUsuario.Dono);
        Assert.Throws<RegraDeNegocioException>(() => LocalEstoque.DoVendedor(dono));
    }

    [Fact]
    public void RN48_avaria_tira_do_carro_e_poe_nos_avariados()
    {
        var movimentos = new List<MovimentoEstoque> { MovimentoEstoque.Entrada(_c.Panela.Padrao!, _c.Carro, 10, _c.Vendedor.Id) };
        var (saida, entrada) = MovimentoEstoque.Avaria(_c.Panela.Padrao!, _c.Carro, _c.Avariados, 2, _c.Vendedor.Id);
        movimentos.AddRange([saida, entrada]);

        Assert.Equal(8, Estoque.Saldo(movimentos, _c.Panela.Padrao!.Id, _c.Carro.Id));
        Assert.Equal(2, Estoque.Saldo(movimentos, _c.Panela.Padrao!.Id, _c.Avariados.Id));
    }

    [Fact]
    public void RN49_RN53_devolucao_sem_defeito_volta_ao_carro_e_venda_fica_devolvida()
    {
        var venda = _c.Vender(itens: [new ItemNovo(_c.Panela, 1)], parcelas: 1);
        var movimentos = venda.GerarSaidasDeEstoque(_c.Carro).ToList();
        var item = venda.Itens[0];

        var devolucao = new Ocorrencia(item, TipoOcorrencia.Devolucao, 1, comDefeito: false, "Desistiu", DateTime.UtcNow, _c.Vendedor.Id);
        movimentos.Add(MovimentoEstoque.Retorno(devolucao, item.VariacaoId, 1, _c.Carro, _c.Vendedor.Id));

        Assert.Equal(0, Estoque.Saldo(movimentos, _c.Panela.Padrao!.Id, _c.Carro.Id));
        Assert.Equal(SituacaoVenda.Devolvida, venda.Situacao);
    }

    [Fact]
    public void RN48_troca_por_defeito_nao_devolve_a_venda()
    {
        var venda = _c.Vender(itens: [new ItemNovo(_c.Panela, 1)], parcelas: 1);
        _ = new Ocorrencia(venda.Itens[0], TipoOcorrencia.TrocaMesmoProduto, 1, comDefeito: true, "Cabo solto", DateTime.UtcNow, _c.Vendedor.Id);

        Assert.Equal(SituacaoVenda.Ativa, venda.Situacao);
    }

    [Fact]
    public void RN46_nao_devolve_mais_do_que_foi_vendido()
    {
        var venda = _c.Vender(itens: [new ItemNovo(_c.Panela, 2)], parcelas: 1);
        var item = venda.Itens[0];
        _ = new Ocorrencia(item, TipoOcorrencia.Devolucao, 2, false, "Desistiu", DateTime.UtcNow, _c.Vendedor.Id);

        var ex = Assert.Throws<RegraDeNegocioException>(() =>
            new Ocorrencia(item, TipoOcorrencia.Devolucao, 1, false, "De novo", DateTime.UtcNow, _c.Vendedor.Id));
        Assert.Equal("RN-46", ex.Regra);
    }

    [Fact]
    public void RN50_troca_por_outro_produto_exige_o_produto_novo_e_guarda_o_preco()
    {
        var venda = _c.Vender(itens: [new ItemNovo(_c.Toalha, 1)], parcelas: 1);
        var item = venda.Itens[0];

        Assert.Throws<RegraDeNegocioException>(() =>
            new Ocorrencia(item, TipoOcorrencia.TrocaOutroProduto, 1, false, "Quer outro", DateTime.UtcNow, _c.Vendedor.Id));

        var troca = new Ocorrencia(item, TipoOcorrencia.TrocaOutroProduto, 1, false, "Quer outro", DateTime.UtcNow,
            _c.Vendedor.Id, AcertoOcorrencia.AbaterSaldo, 60m, variacaoNova: _c.Panela.Padrao);
        Assert.Equal(80m, troca.PrecoNovo);
    }

    [Fact]
    public void RN52_credito_e_usado_uma_vez_so_e_pelo_mesmo_cliente()
    {
        var credito = new Credito(_c.Cliente, 30m, origem: null);
        var venda = _c.Vender();
        credito.UsarNa(venda);

        Assert.False(credito.Disponivel);
        Assert.Throws<RegraDeNegocioException>(() => credito.UsarNa(venda));
    }

    [Fact]
    public void RN47_arrependimento_em_ate_7_dias()
    {
        var venda = _c.Vender();
        Assert.True(Ocorrencia.DentroDoPrazoDeArrependimento(venda, venda.CriadaEm.AddDays(7)));
        Assert.False(Ocorrencia.DentroDoPrazoDeArrependimento(venda, venda.CriadaEm.AddDays(8)));
    }
}
