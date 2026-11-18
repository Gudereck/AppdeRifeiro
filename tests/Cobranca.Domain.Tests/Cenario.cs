using Cobranca.Domain;
using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Tests;

/// <summary>Uma loja com dono, vendedor, cliente e dois produtos, para os testes.</summary>
internal class Cenario
{
    public static readonly DateOnly Hoje = new(2026, 11, 16);

    public Loja Loja { get; } = new("Loja Teste", "12.345.678/0001-90", "São Paulo", "sp", DateTime.UtcNow);
    public Usuario Vendedor { get; }
    public Cliente Cliente { get; }
    public Produto Panela { get; }
    public Produto Toalha { get; }

    public Cenario()
    {
        Vendedor = new Usuario(Loja.Id, "Carlos", "carlos@teste.com", "hash", PerfilUsuario.Vendedor);
        Cliente = NovoCliente("Maria");
        Panela = new Produto(Loja.Id, "Panela", 80m, Vendedor.Id);
        Toalha = new Produto(Loja.Id, "Toalha", 20m, Vendedor.Id);
    }

    public Cliente NovoCliente(string nome, Usuario? vendedor = null) =>
        new(Guid.NewGuid(), Loja.Id, (vendedor ?? Vendedor).Id, nome, "11999990000",
            new Endereco("Rua A", "10", "Centro", "São Paulo", "SP"));

    public Venda Vender(decimal entrada = 0m, int parcelas = 3, SituacaoAssinatura situacao = SituacaoAssinatura.Ativa,
        Cliente? cliente = null, params ItemNovo[] itens) =>
        Venda.Criar(Guid.NewGuid(), situacao, cliente ?? Cliente, Vendedor.Id, DateTime.UtcNow,
            itens.Length > 0 ? itens : [new ItemNovo(Panela, 1), new ItemNovo(Toalha, 1)],
            entrada, FrequenciaParcelas.Mensal, parcelas, Hoje);
}
