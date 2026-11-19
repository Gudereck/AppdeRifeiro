using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

/// <summary>
/// Comando de linha para cadastrar uma loja e o dono dela, enquanto o painel do administrador não existe.
///
///   dotnet Cobranca.Api.dll criar-loja --loja "Loja X" --documento 12345678000190 --cidade "São Paulo" --uf SP
///       --dono "Ana" --email ana@lojax.com [--dias-teste 30] [--valor-plano 149.90]
///
/// A senha vem da variável SENHA_DONO ou é pedida no terminal (assim não fica no histórico do shell).
/// </summary>
public static class CriarLoja
{
    public const string Comando = "criar-loja";

    public static async Task<int> ExecutarAsync(IServiceProvider servicos, string[] args)
    {
        var opcoes = Ler(args);
        string Obrigatorio(string nome) =>
            opcoes.TryGetValue(nome, out var v) && !string.IsNullOrWhiteSpace(v) ? v.Trim()
                : throw new ArgumentException($"Falta --{nome}.");

        try
        {
            var email = Obrigatorio("email").ToLowerInvariant();
            var senha = Environment.GetEnvironmentVariable("SENHA_DONO") ?? PedirSenha();
            if (senha.Length < Senhas.TamanhoMinimo)
                throw new ArgumentException($"A senha precisa ter pelo menos {Senhas.TamanhoMinimo} caracteres.");
            var diasTeste = opcoes.TryGetValue("dias-teste", out var d) ? int.Parse(d) : 30;
            var valorPlano = opcoes.TryGetValue("valor-plano", out var vp) ? decimal.Parse(vp, System.Globalization.CultureInfo.InvariantCulture) : 0m;

            using var escopo = servicos.CreateScope();
            var db = escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>();
            if (await db.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email))
                throw new ArgumentException($"O e-mail {email} já está em uso.");

            var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
            var plano = await db.Planos.FirstOrDefaultAsync(p => p.Ativo && p.ValorMensal == valorPlano)
                        ?? db.Planos.Add(new Plano("Padrão", valorPlano)).Entity;
            var loja = new Loja(Obrigatorio("loja"), Obrigatorio("documento"), Obrigatorio("cidade"), Obrigatorio("uf"), DateTime.UtcNow);
            var dono = new Usuario(loja.Id, Obrigatorio("dono"), email, Senhas.GerarHash(senha), PerfilUsuario.Dono);

            db.Lojas.Add(loja);
            db.Assinaturas.Add(new Assinatura(loja.Id, plano.Id, hoje, diasTeste, diaVencimento: Math.Min(hoje.Day, 28)));
            db.Usuarios.Add(dono);
            await db.SaveChangesAsync();

            Console.WriteLine($"Loja \"{loja.NomeFantasia}\" criada. O dono entra com {email}. Teste até {hoje.AddDays(diasTeste):dd/MM/yyyy}.");
            return 0;
        }
        catch (Exception e) when (e is ArgumentException or FormatException or Domain.Comum.RegraDeNegocioException or DbUpdateException)
        {
            Console.Error.WriteLine("Erro: " + (e.InnerException?.Message ?? e.Message));
            return 1;
        }
    }

    private static Dictionary<string, string> Ler(string[] args)
    {
        var opcoes = new Dictionary<string, string>();
        for (var i = 0; i < args.Length - 1; i++)
            if (args[i].StartsWith("--")) opcoes[args[i][2..]] = args[++i];
        return opcoes;
    }

    private static string PedirSenha()
    {
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
        Console.Write("Senha do dono: ");
        var senha = new System.Text.StringBuilder();
        while (true)
        {
            var tecla = Console.ReadKey(intercept: true);
            if (tecla.Key == ConsoleKey.Enter) break;
            if (tecla.Key == ConsoleKey.Backspace) { if (senha.Length > 0) senha.Length--; }
            else senha.Append(tecla.KeyChar);
        }
        Console.WriteLine();
        return senha.ToString();
    }
}
