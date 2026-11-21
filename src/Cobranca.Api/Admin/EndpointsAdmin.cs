using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Admin;

/// <summary>Rotas do administrador do sistema. O grupo inteiro exige o perfil Admin.</summary>
public static class EndpointsAdmin
{
    public record LojaResumo(Guid Id, string Nome, string Cidade, string UF, DateTime CriadaEm, string Situacao);

    public static void MapAdmin(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/admin").WithTags("Administração").RequireAuthorization(Politicas.Admin);
        g.MapGet("/lojas", Lojas);
    }

    /// <summary>Todas as lojas e a situação da assinatura de cada uma (RN-03).</summary>
    private static async Task<IResult> Lojas(CobrancaDbContext db, TimeProvider relogio)
    {
        var hoje = relogio.Hoje();
        var lojas = await db.Lojas.AsNoTracking().OrderBy(l => l.NomeFantasia).ToListAsync();
        var resumo = new List<LojaResumo>(lojas.Count);
        foreach (var l in lojas)
            resumo.Add(new LojaResumo(l.Id, l.NomeFantasia, l.Cidade, l.UF, l.CriadaEm,
                (await SituacaoDaLoja.Calcular(db, l.Id, hoje))?.ToString() ?? "SemAssinatura"));
        return Results.Ok(resumo);
    }
}
