using System.Security.Claims;
using Cobranca.Api.Comum;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Autenticacao;

public static class EndpointsAutenticacao
{
    public record PedidoLogin(string? Email, string? Senha);

    private const string MsgFalha = "E-mail ou senha incorretos.";

    // Hash de uma senha qualquer: quando o e-mail não existe, conferimos contra ele
    // para a resposta demorar o mesmo e não revelar quais e-mails estão cadastrados.
    private static readonly string HashFalso = Senhas.Hash(Guid.NewGuid().ToString());

    public static void MapAutenticacao(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/auth").WithTags("Autenticação");
        g.MapPost("/login", Entrar).AllowAnonymous().RequireRateLimiting(LimiteLogin.Politica);
        g.MapGet("/eu", Eu).RequireAuthorization();
    }

    /// <summary>RN-05, RN-06 e RN-07. O login é só e-mail e senha: a loja vem do cadastro do usuário.</summary>
    private static async Task<IResult> Entrar(PedidoLogin pedido, CobrancaDbContext db, GeradorDeToken tokens, TimeProvider relogio)
    {
        var email = (pedido.Email ?? "").Trim().ToLowerInvariant();
        var senha = pedido.Senha ?? "";
        if (email.Length == 0 || senha.Length == 0) return Falha(401, MsgFalha);

        var admin = await db.Administradores.FirstOrDefaultAsync(a => a.Email == email);
        if (admin is not null)
        {
            if (!Senhas.Confere(admin.SenhaHash, senha)) return Falha(401, MsgFalha);
            if (!admin.Ativo) return Falha(403, "Seu acesso foi desativado.");
            return Results.Ok(tokens.Gerar(new UsuarioLogado(admin.Id, admin.Nome, admin.Email, "Admin", null, null)));
        }

        // O e-mail é único no sistema todo; a busca ignora o filtro por loja porque ainda não sabemos a loja.
        var usuario = await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email);
        if (usuario is null)
        {
            Senhas.Confere(HashFalso, senha);
            return Falha(401, MsgFalha);
        }
        if (!Senhas.Confere(usuario.SenhaHash, senha)) return Falha(401, MsgFalha);
        if (!usuario.Ativo) return Falha(403, "Seu acesso foi desativado. Fale com o dono da loja."); // RN-07

        var loja = await db.Lojas.FirstAsync(l => l.Id == usuario.LojaId);
        var situacao = await SituacaoDaLoja.Calcular(db, loja.Id, relogio.Hoje());
        if (!SituacaoDaLoja.PermiteLogin(situacao))
            return Falha(403, "O plano desta loja foi cancelado. Fale com o suporte do RotaCred."); // RN-05

        return Results.Ok(tokens.Gerar(new UsuarioLogado(
            usuario.Id, usuario.Nome, usuario.Email, usuario.Perfil.ToString(), loja.Id, loja.NomeFantasia)));
    }

    /// <summary>Confere se a sessão ainda vale (usado quando o site é reaberto).</summary>
    private static async Task<IResult> Eu(ClaimsPrincipal user, CobrancaDbContext db, TimeProvider relogio)
    {
        if (!Guid.TryParse(user.FindFirst(Claims.Id)?.Value, out var id)) return Results.Unauthorized();

        if (user.IsInRole("Admin"))
        {
            var admin = await db.Administradores.FirstOrDefaultAsync(a => a.Id == id && a.Ativo);
            return admin is null
                ? Results.Unauthorized()
                : Results.Ok(new UsuarioLogado(admin.Id, admin.Nome, admin.Email, "Admin", null, null));
        }

        // Aqui o filtro por loja já vale: a loja vem do token.
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id && u.Ativo);
        if (usuario is null) return Results.Unauthorized();
        var loja = await db.Lojas.FirstAsync(l => l.Id == usuario.LojaId);
        if (!SituacaoDaLoja.PermiteLogin(await SituacaoDaLoja.Calcular(db, loja.Id, relogio.Hoje())))
            return Results.Unauthorized();

        return Results.Ok(new UsuarioLogado(
            usuario.Id, usuario.Nome, usuario.Email, usuario.Perfil.ToString(), loja.Id, loja.NomeFantasia));
    }

    private static IResult Falha(int status, string mensagem) => Results.Problem(statusCode: status, title: mensagem);
}

public static class LimiteLogin
{
    public const string Politica = "login";
    public const int TentativasPorMinuto = 10;
}
