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
    public static async Task<UsuarioLogado?> Conferir(ClaimsPrincipal p, CobrancaDbContext db, DateOnly hoje)
    {
        if (!Guid.TryParse(p.FindFirst(Claims.Id)?.Value, out var id)) return null;
        var perfil = p.FindFirst(Claims.Perfil)?.Value;

        if (perfil == "Admin")
        {
            var admin = await db.Administradores.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id && a.Ativo);
            return admin is null ? null : new UsuarioLogado(admin.Id, admin.Nome, admin.Email, "Admin", null, null);
        }

        if (!Guid.TryParse(p.FindFirst(Claims.LojaId)?.Value, out var lojaId)) return null;

        // Neste ponto o filtro por loja ainda não sabe a loja: a consulta diz a loja explicitamente.
        var usuario = await db.Usuarios.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id && u.LojaId == lojaId && u.Ativo);
        if (usuario is null || usuario.Perfil.ToString() != perfil) return null; // perfil mudou: entrar de novo

        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == lojaId);
        if (!SituacaoDaLoja.PermiteLogin(await SituacaoDaLoja.Calcular(db, lojaId, hoje))) return null;

        return new UsuarioLogado(usuario.Id, usuario.Nome, usuario.Email, perfil, loja.Id, loja.NomeFantasia);
    }

    public static void Guardar(HttpContext ctx, UsuarioLogado u) => ctx.Items[ChaveItem] = u;

    /// <summary>Quem foi conferido nesta requisição (null em rotas sem login).</summary>
    public static UsuarioLogado? Atual(HttpContext ctx) => ctx.Items[ChaveItem] as UsuarioLogado;
}
