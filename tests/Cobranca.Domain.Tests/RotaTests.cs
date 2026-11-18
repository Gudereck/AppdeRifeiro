using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Tests;

public class RotaTests
{
    private readonly Cenario _c = new();

    private Cliente ClienteComPonto(string nome, Usuario? vendedor = null)
    {
        var cliente = _c.NovoCliente(nome, vendedor);
        cliente.DefinirLocalizacao(-23.55, -46.63);
        return cliente;
    }

    [Fact]
    public void RN39_paradas_numeradas_em_ordem()
    {
        var rota = new Rota(_c.Vendedor, Cenario.Hoje, DateTime.UtcNow, 12.345m);
        rota.AdicionarParada(ClienteComPonto("A"), new TimeOnly(9, 0));
        rota.AdicionarParada(ClienteComPonto("B"), new TimeOnly(9, 20));

        Assert.Equal([1, 2], rota.Paradas.Select(p => p.Ordem));
        Assert.Equal(12.35m, rota.DistanciaKm);
    }

    [Fact]
    public void RN34_cliente_aparece_uma_vez_so()
    {
        var rota = new Rota(_c.Vendedor, Cenario.Hoje, DateTime.UtcNow, 0);
        var cliente = ClienteComPonto("A");
        rota.AdicionarParada(cliente, new TimeOnly(9, 0));

        var ex = Assert.Throws<RegraDeNegocioException>(() => rota.AdicionarParada(cliente, new TimeOnly(9, 30)));
        Assert.Equal("RN-34", ex.Regra);
    }

    [Fact]
    public void RN15_cliente_sem_localizacao_fica_fora()
    {
        var rota = new Rota(_c.Vendedor, Cenario.Hoje, DateTime.UtcNow, 0);
        var ex = Assert.Throws<RegraDeNegocioException>(() => rota.AdicionarParada(_c.NovoCliente("Sem GPS"), new TimeOnly(9, 0)));
        Assert.Equal("RN-15", ex.Regra);
    }

    [Fact]
    public void RN33_cliente_de_outro_vendedor_nao_entra()
    {
        var outro = new Usuario(_c.Loja.Id, "Fernanda", "f@teste.com", "hash", PerfilUsuario.Vendedor);
        var rota = new Rota(_c.Vendedor, Cenario.Hoje, DateTime.UtcNow, 0);

        var ex = Assert.Throws<RegraDeNegocioException>(() => rota.AdicionarParada(ClienteComPonto("X", outro), new TimeOnly(9, 0)));
        Assert.Equal("RN-33", ex.Regra);
    }
}
