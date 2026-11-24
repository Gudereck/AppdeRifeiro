using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Cobranca.Api.Comum;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Autenticacao;

/// <summary>
/// Confere, a cada requisição com token, se a pessoa ainda pode usar o sistema.
/// Sem isso, um vendedor desativado (RN-07) ou uma loja cancelada (RN-05) continuaria
/// entrando até o token vencer (12 horas).
/// </summary>
public static class VerificacaoDeSessao
{
    private const string ChaveItem = "usuario-logado";

    /// <summary>Devolve quem está logado, ou null se o token não vale mais.</summary>
    public static async Task<UsuarioLogado?> Conferir(
        ClaimsPrincipal p, CobrancaDbContext db, ConfiguracaoLogin config, DateOnly hoje, CancellationToken ct = default)
    {
        var id = p.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var email = p.FindFirstValue(JwtRegisteredClaimNames.Email);
        var perfil = p.FindFirstValue(LoginEndpoints.ClaimPerfil);
        var versaoSenha = p.FindFirstValue(LoginEndpoints.ClaimVersaoSenha);

        // Administrador do .env: vale enquanto o e-mail do token for o configurado agora.
        if (perfil == ConfiguracaoLogin.PerfilAdmin)
            return id == "admin" && config.AdminConfigurado && email == config.AdminEmail
                   && versaoSenha == Senhas.Versao(config.AdminSenhaHash!)
                ? new UsuarioLogado("admin", p.FindFirstValue(JwtRegisteredClaimNames.Name) ?? "Administrador", email!, perfil, null)
                : null;

        if (!Guid.TryParse(id, out var usuarioId) || !Guid.TryParse(p.FindFirstValue(LoginEndpoints.ClaimLoja), out var lojaId))
            return null;

        // Neste ponto o filtro por loja ainda não sabe a loja: a consulta diz a loja explicitamente.
        var usuario = await db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == usuarioId && u.LojaId == lojaId && u.Ativo, ct);
        if (usuario is null || usuario.Perfil.ToString() != perfil) return null; // perfil mudou: entrar de novo
        if (versaoSenha != Senhas.Versao(usuario.SenhaHash)) return null; // senha trocada: entrar de novo
        if (!SituacaoDaLoja.PermiteLogin(await SituacaoDaLoja.Calcular(db, lojaId, hoje, ct))) return null;

        return new UsuarioLogado(usuario.Id.ToString(), usuario.Nome, usuario.Email, perfil, lojaId);
    }

    public static void Guardar(HttpContext ctx, UsuarioLogado u) => ctx.Items[ChaveItem] = u;

    /// <summary>Quem foi conferido nesta requisição (null em rotas sem login).</summary>
    public static UsuarioLogado? Atual(HttpContext ctx) => ctx.Items[ChaveItem] as UsuarioLogado;
}
