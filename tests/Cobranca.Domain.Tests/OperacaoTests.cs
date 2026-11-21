using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Tests;

public class OperacaoTests
{
    private readonly Cenario _c = new();

    [Fact]
    public void Fechamento_trava_o_periodo_do_vendedor()
    {
        var novembro = new Fechamento(_c.Vendedor, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 15), DateTime.UtcNow, _c.Vendedor.Id, []);

        Assert.Throws<RegraDeNegocioException>(() => Fechamento.ExigirAberto([novembro], _c.Vendedor.Id, new DateOnly(2026, 11, 10)));
        Fechamento.ExigirAberto([novembro], _c.Vendedor.Id, new DateOnly(2026, 11, 16)); // depois do período: liberado
        Fechamento.ExigirAberto([novembro], Guid.NewGuid(), new DateOnly(2026, 11, 10));  // outro vendedor: liberado
    }

    [Fact]
    public void Fechamento_nao_sobrepoe_periodo_ja_fechado()
    {
        var primeira = new Fechamento(_c.Vendedor, new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 15), DateTime.UtcNow, _c.Vendedor.Id, []);

        Assert.Throws<RegraDeNegocioException>(() =>
            new Fechamento(_c.Vendedor, new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 30), DateTime.UtcNow, _c.Vendedor.Id, [primeira]));
        _ = new Fechamento(_c.Vendedor, new DateOnly(2026, 11, 16), new DateOnly(2026, 11, 30), DateTime.UtcNow, _c.Vendedor.Id, [primeira]);
    }

    [Fact]
    public void Despesa_precisa_ser_positiva_e_da_mesma_loja()
    {
        var combustivel = new CategoriaDespesa(_c.Loja.Id, "Combustível");
        var despesa = new Despesa(_c.Vendedor, combustivel, 85.50m, Cenario.Hoje, "Posto da esquina");
        Assert.Equal(85.50m, despesa.Valor);

        Assert.Throws<RegraDeNegocioException>(() => new Despesa(_c.Vendedor, combustivel, 0m, Cenario.Hoje));
        Assert.Throws<RegraDeNegocioException>(() => new Despesa(_c.Vendedor, new CategoriaDespesa(Guid.NewGuid(), "X"), 10m, Cenario.Hoje));
    }

    [Fact]
    public void Visita_sem_pagamento_registra_o_motivo()
    {
        var visita = new Visita(_c.Vendedor, _c.Cliente, Cenario.Agora, ResultadoVisita.Ausente, -23.55, -46.63, "Ninguém atendeu");
        Assert.Equal(ResultadoVisita.Ausente, visita.Resultado);

        // Pediu prazo precisa dizer quando voltar
        Assert.Throws<RegraDeNegocioException>(() => new Visita(_c.Vendedor, _c.Cliente, Cenario.Agora, ResultadoVisita.PediuPrazo));
        Assert.Equal(Cenario.Hoje.AddDays(3),
            new Visita(_c.Vendedor, _c.Cliente, Cenario.Agora, ResultadoVisita.PediuPrazo, voltarEm: Cenario.Hoje.AddDays(3)).VoltarEm);
    }

    [Fact]
    public void Cpf_tem_11_digitos()
    {
        _c.Cliente.DefinirCpf("123.456.789-09");
        Assert.Equal("12345678909", _c.Cliente.Cpf);
        Assert.Throws<RegraDeNegocioException>(() => _c.Cliente.DefinirCpf("123"));
        _c.Cliente.DefinirCpf(null);
        Assert.Null(_c.Cliente.Cpf);
    }
}
