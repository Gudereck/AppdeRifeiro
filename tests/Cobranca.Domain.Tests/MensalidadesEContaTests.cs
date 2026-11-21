using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Tests;

/// <summary>Geração automática das mensalidades das lojas e o link de "esqueci a senha".</summary>
public class MensalidadesEContaTests
{
    // Teste de 14 dias a partir de 01/10: acaba em 15/10. Vencimento todo dia 5.
    private static Assinatura NovaAssinatura() => new(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 10, 1), diasDeTeste: 14, diaVencimento: 5);

    [Fact]
    public void Primeira_mensalidade_e_o_primeiro_vencimento_depois_do_teste()
    {
        var a = NovaAssinatura();

        var novas = a.GerarMensalidadesAte(new DateOnly(2026, 11, 2), 99m);

        // 05/10 cai dentro do teste: a primeira é a de novembro, criada no dia 1º, antes de vencer.
        var m = Assert.Single(novas);
        Assert.Equal(new DateOnly(2026, 11, 5), m.Vencimento);
        Assert.Equal(99m, m.Valor);
        Assert.Equal(SituacaoAssinatura.Ativa, a.Situacao(new DateOnly(2026, 11, 2)));
    }

    [Fact]
    public void Gerar_de_novo_nao_duplica_e_completa_os_meses_que_faltam()
    {
        var a = NovaAssinatura();
        a.GerarMensalidadesAte(new DateOnly(2026, 11, 2), 99m);

        Assert.Empty(a.GerarMensalidadesAte(new DateOnly(2026, 11, 20), 99m));
        var novas = a.GerarMensalidadesAte(new DateOnly(2027, 1, 10), 99m);

        Assert.Equal([new DateOnly(2026, 12, 1), new DateOnly(2027, 1, 1)], novas.Select(m => m.Competencia));
    }

    [Fact]
    public void Mensalidade_nao_paga_deixa_a_loja_atrasada_depois_do_vencimento()
    {
        var a = NovaAssinatura();
        var novembro = a.GerarMensalidadesAte(new DateOnly(2026, 11, 1), 99m)[0];

        Assert.Equal(SituacaoAssinatura.Atrasada, a.Situacao(new DateOnly(2026, 11, 6)));
        novembro.RegistrarPagamento(new DateOnly(2026, 11, 7));
        Assert.Equal(SituacaoAssinatura.Ativa, a.Situacao(new DateOnly(2026, 11, 7)));
        novembro.DesfazerPagamento();
        Assert.Equal(SituacaoAssinatura.Atrasada, a.Situacao(new DateOnly(2026, 11, 7)));
    }

    [Fact]
    public void Cancelada_nao_gera_e_ao_reativar_nao_cobra_os_meses_cancelados()
    {
        var a = NovaAssinatura();
        a.GerarMensalidadesAte(new DateOnly(2026, 11, 1), 99m);
        a.Cancelar(new DateTime(2026, 11, 10, 12, 0, 0, DateTimeKind.Utc));

        Assert.Empty(a.GerarMensalidadesAte(new DateOnly(2027, 2, 1), 99m));

        a.Reativar(new DateOnly(2027, 3, 15));
        var novas = a.GerarMensalidadesAte(new DateOnly(2027, 3, 15), 99m);

        Assert.Equal([new DateOnly(2027, 3, 1)], novas.Select(m => m.Competencia));
    }

    [Fact]
    public void Link_de_redefinicao_vale_uma_vez_e_por_uma_hora()
    {
        var agora = new DateTime(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc);
        var (pedido, codigo) = RedefinicaoSenha.Criar(Guid.NewGuid(), agora);

        Assert.Equal(RedefinicaoSenha.Hash(codigo), pedido.CodigoHash);
        Assert.NotEqual(codigo, pedido.CodigoHash); // no banco fica só o hash
        Assert.False(pedido.Valida(agora.AddHours(1).AddSeconds(1)));

        pedido.Usar(agora.AddMinutes(10));
        Assert.Throws<RegraDeNegocioException>(() => pedido.Usar(agora.AddMinutes(11)));
    }

    [Fact]
    public void Codigos_de_redefinicao_sao_diferentes_a_cada_pedido()
    {
        var agora = DateTime.UtcNow;
        var codigos = Enumerable.Range(0, 20).Select(_ => RedefinicaoSenha.Criar(Guid.NewGuid(), agora).codigo).ToHashSet();

        Assert.Equal(20, codigos.Count);
        Assert.All(codigos, c => Assert.True(c.Length >= 40));
    }
}
