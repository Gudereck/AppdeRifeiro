using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Domain.Servicos;

namespace Cobranca.Domain.Tests;

public class ConsignadoTests
{
    private readonly Cenario _c = new();

    [Fact]
    public void Consignado_nasce_sem_parcelas_aguardando_acerto()
    {
        var venda = _c.Consignar();

        Assert.Equal(ModalidadeVenda.Consignado, venda.Modalidade);
        Assert.Equal(SituacaoVenda.AguardandoAcerto, venda.Situacao);
        Assert.Empty(venda.Parcelas);
        Assert.Equal(0m, venda.Total); // ainda não vendeu nada de fato
    }

    [Fact]
    public void Acerto_define_vendido_brinde_e_devolvido_e_gera_a_parcela()
    {
        // Deixou 2 panelas (R$ 80) e 5 toalhas (R$ 20)
        var venda = _c.Consignar();
        var panela = venda.Itens.Single(i => i.VariacaoId == _c.Panela.Padrao!.Id);
        var toalha = venda.Itens.Single(i => i.VariacaoId == _c.Toalha.Padrao!.Id);

        var acerto = venda.Acertar(Guid.NewGuid(), Cenario.Agora.AddDays(15), _c.Vendedor.Id,
            [new ResultadoItemAcerto(panela, 1), new ResultadoItemAcerto(toalha, 3, QuantidadeBrinde: 1)], desconto: 10m);

        Assert.Equal(140m, acerto.ValorVendido);     // 1×80 + 3×20
        Assert.Equal(130m, acerto.ValorAPagar);      // menos R$ 10 de desconto
        Assert.Equal(1, acerto.Itens.Single(i => i.ItemVendaId == panela.Id).QuantidadeDevolvida);
        Assert.Equal(1, acerto.Itens.Single(i => i.ItemVendaId == toalha.Id).QuantidadeDevolvida);
        Assert.Equal(130m, venda.Total - acerto.Desconto);

        var parcela = Assert.Single(venda.Parcelas);
        Assert.Equal(130m, parcela.Valor);
        Assert.Equal(DateOnly.FromDateTime(acerto.RealizadoEm), parcela.Vencimento); // cobra na hora
        Assert.Equal(SituacaoVenda.Ativa, venda.Situacao);
    }

    [Fact]
    public void Pagamento_parcial_no_acerto_vira_divida_cobrada_depois()
    {
        var venda = _c.Consignar(new ItemNovo(_c.Panela, 2));
        var acerto = venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id, [new ResultadoItemAcerto(venda.Itens[0], 2)]);
        var parcela = venda.Parcelas[0];

        parcela.RegistrarPagamento(Guid.NewGuid(), 100m, FormaPagamento.Pix, Cenario.Agora, _c.Vendedor.Id);

        Assert.Equal(60m, parcela.Saldo);
        Assert.True(parcela.EstaAtrasada(Cenario.Hoje.AddDays(1))); // no dia seguinte já entra na rota de cobrança
    }

    [Fact]
    public void Devolveu_tudo_no_acerto()
    {
        var venda = _c.Consignar(new ItemNovo(_c.Panela, 2));
        venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id, [new ResultadoItemAcerto(venda.Itens[0], 0)]);

        Assert.Empty(venda.Parcelas);
        Assert.Equal(SituacaoVenda.Devolvida, venda.Situacao);
    }

    [Fact]
    public void Estoque_sai_na_entrega_e_volta_o_que_foi_devolvido()
    {
        var movimentos = new List<MovimentoEstoque> { MovimentoEstoque.Entrada(_c.Toalha.Padrao!, _c.Carro, 10, _c.Vendedor.Id) };
        var venda = _c.Consignar(new ItemNovo(_c.Toalha, 5));
        movimentos.AddRange(venda.GerarSaidasDeEstoque(_c.Carro));
        Assert.Equal(5, Estoque.Saldo(movimentos, _c.Toalha.Padrao!.Id, _c.Carro.Id));

        var acerto = venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id, [new ResultadoItemAcerto(venda.Itens[0], 2, 1)]);
        movimentos.AddRange(acerto.GerarRetornos(_c.Carro));

        Assert.Equal(7, Estoque.Saldo(movimentos, _c.Toalha.Padrao!.Id, _c.Carro.Id)); // voltaram 2 (5 − 2 vendidas − 1 brinde)
    }

    [Fact]
    public void Acerto_invalido_e_recusado()
    {
        var venda = _c.Consignar(new ItemNovo(_c.Panela, 2), new ItemNovo(_c.Toalha, 1));
        var panela = venda.Itens[0];

        // Vendido + brinde maior que o deixado
        Assert.Throws<RegraDeNegocioException>(() =>
            venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id,
                [new ResultadoItemAcerto(panela, 2, 1), new ResultadoItemAcerto(venda.Itens[1], 0)]));
        // Faltou informar um item
        Assert.Throws<RegraDeNegocioException>(() =>
            venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id, [new ResultadoItemAcerto(panela, 1)]));
        // Desconto maior que o vendido
        Assert.Throws<RegraDeNegocioException>(() =>
            venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id,
                [new ResultadoItemAcerto(panela, 1), new ResultadoItemAcerto(venda.Itens[1], 0)], desconto: 81m));
    }

    [Fact]
    public void Acerto_so_uma_vez_e_so_no_consignado()
    {
        var venda = _c.Consignar(new ItemNovo(_c.Panela, 1));
        venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id, [new ResultadoItemAcerto(venda.Itens[0], 1)]);
        Assert.Throws<RegraDeNegocioException>(() =>
            venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id, [new ResultadoItemAcerto(venda.Itens[0], 1)]));

        var crediario = _c.Vender();
        Assert.Throws<RegraDeNegocioException>(() =>
            crediario.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id, [new ResultadoItemAcerto(crediario.Itens[0], 1)]));
    }

    [Fact]
    public void Acerto_pode_parcelar_o_que_ficou()
    {
        var venda = _c.Consignar(new ItemNovo(_c.Panela, 3));
        venda.Acertar(Guid.NewGuid(), Cenario.Agora, _c.Vendedor.Id, [new ResultadoItemAcerto(venda.Itens[0], 3)],
            quantidadeParcelas: 3, frequencia: FrequenciaParcelas.Quinzenal);

        Assert.Equal([80m, 80m, 80m], venda.Parcelas.Select(p => p.Valor));
        Assert.Equal(Cenario.Hoje.AddDays(30), venda.Parcelas[2].Vencimento);
    }
}
