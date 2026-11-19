using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

/// <summary>
/// Só em desenvolvimento e com o banco vazio: cria uma loja para testar a API e o front.
/// Enquanto o painel do administrador não existe, é o jeito de ter alguém para fazer login.
/// </summary>
public static class DadosDemo
{
    public const string SenhaDemo = "demo1234";

    public static async Task CriarSeVazioAsync(IServiceProvider servicos, ILogger logger)
    {
        using var escopo = servicos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>();
        if (await db.Lojas.AnyAsync()) return;

        var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
        var plano = new Plano("Padrão", 149.90m);
        var loja = new Loja("Loja Demonstração", "00000000000191", "São Paulo", "SP", DateTime.UtcNow);
        var dono = new Usuario(loja.Id, "Dona Ana", "dono@demo.com", Senhas.GerarHash(SenhaDemo), PerfilUsuario.Dono);
        var vendedor = new Usuario(loja.Id, "Carlos Vendedor", "vendedor@demo.com", Senhas.GerarHash(SenhaDemo), PerfilUsuario.Vendedor);
        var cozinha = new Categoria(loja.Id, "Cozinha");
        var cama = new Categoria(loja.Id, "Cama e banho");
        var panela = new Produto(loja.Id, "Jogo de panelas", 289.90m, dono.Id, cozinha.Id);
        var toalha = new Produto(loja.Id, "Toalha de banho", 39.90m, dono.Id, cama.Id);
        var lencol = new Produto(loja.Id, "Jogo de lençol casal", 119.90m, dono.Id, cama.Id);
        var cliente = new Cliente(Guid.CreateVersion7(), loja.Id, vendedor.Id, "Maria Souza", "11988887777",
            new Endereco("Rua das Flores", "120", "Centro", "São Paulo", "SP"));
        cliente.DefinirLocalizacao(-23.5505, -46.6333);

        db.AddRange(plano, loja);
        db.Assinaturas.Add(new Assinatura(loja.Id, plano.Id, hoje, diasDeTeste: 30, diaVencimento: 10));
        db.AddRange(dono, vendedor, cozinha, cama, panela, toalha, lencol, cliente);
        db.MovimentosEstoque.AddRange(
            MovimentoEstoque.Entrada(panela, 5, dono.Id),
            MovimentoEstoque.Entrada(toalha, 20, dono.Id),
            MovimentoEstoque.Entrada(lencol, 1, dono.Id));
        await db.SaveChangesAsync();

        logger.LogInformation("Dados de demonstração criados. Logins: dono@demo.com e vendedor@demo.com, senha {Senha}", SenhaDemo);
    }
}
