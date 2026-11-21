using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

/// <summary>
/// Comandos de terminal, rodados na VPS com: docker compose exec -it api dotnet Cobranca.Api.dll &lt;comando&gt;
/// A senha vem da variável SENHA (ou SENHA_DONO) ou é pedida sem aparecer na tela.
/// </summary>
public static class Comandos
{
    /// <summary>criar-admin --nome "Seu Nome" --email voce@exemplo.com</summary>
    public const string CriarAdmin = "criar-admin";

    /// <summary>redefinir-senha --email pessoa@exemplo.com (vale para dono, vendedor e administrador)</summary>
    public const string RedefinirSenha = "redefinir-senha";

    public static async Task<int> CriarAdminAsync(IServiceProvider servicos, string[] args)
    {
        var opcoes = CriarLoja.Ler(args);
        if (!opcoes.TryGetValue("nome", out var nome) || !opcoes.TryGetValue("email", out var email))
            return Erro("Use: criar-admin --nome \"Seu Nome\" --email voce@exemplo.com");
        email = email.Trim().ToLowerInvariant();
        var senha = LerSenha();
        if (senha is null) return Erro($"A senha precisa ter pelo menos {Senhas.TamanhoMinimo} caracteres.");

        using var escopo = servicos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>();
        if (await db.Administradores.AnyAsync(a => a.Email == email) || await db.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email))
            return Erro($"O e-mail {email} já está em uso.");
        db.Administradores.Add(new Administrador(nome, email, Senhas.GerarHash(senha)));
        await db.SaveChangesAsync();
        Console.WriteLine($"Administrador criado. Entre com {email} na tela de login do sistema.");
        return 0;
    }

    public static async Task<int> RedefinirSenhaAsync(IServiceProvider servicos, string[] args)
    {
        var opcoes = CriarLoja.Ler(args);
        if (!opcoes.TryGetValue("email", out var email)) return Erro("Use: redefinir-senha --email pessoa@exemplo.com");
        email = email.Trim().ToLowerInvariant();

        using var escopo = servicos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>();
        var usuario = await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email);
        var admin = usuario is null ? await db.Administradores.FirstOrDefaultAsync(a => a.Email == email) : null;
        if (usuario is null && admin is null) return Erro($"Nenhuma conta com o e-mail {email}.");

        var senha = LerSenha();
        if (senha is null) return Erro($"A senha precisa ter pelo menos {Senhas.TamanhoMinimo} caracteres.");
        var hash = Senhas.GerarHash(senha);
        usuario?.AlterarSenha(hash);
        admin?.AlterarSenha(hash);
        await db.SaveChangesAsync();
        Console.WriteLine($"Senha de {email} alterada.");
        return 0;
    }

    private static string? LerSenha()
    {
        var senha = Environment.GetEnvironmentVariable("SENHA") ?? Environment.GetEnvironmentVariable("SENHA_DONO") ?? CriarLoja.PedirSenha();
        return senha.Length >= Senhas.TamanhoMinimo ? senha : null;
    }

    private static int Erro(string mensagem)
    {
        Console.Error.WriteLine("Erro: " + mensagem);
        return 1;
    }
}
