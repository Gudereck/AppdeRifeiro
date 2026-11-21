using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

public static class SituacaoDaLoja
{
    /// <summary>
    /// RN-03: situação pela assinatura mais recente da loja. Null quando a loja ainda não tem assinatura.
    /// </summary>
    public static async Task<SituacaoAssinatura?> Calcular(CobrancaDbContext db, Guid lojaId, DateOnly hoje, CancellationToken ct = default)
    {
        var assinatura = await db.Assinaturas.AsNoTracking()
            .Include(a => a.Mensalidades)
            .Where(a => a.LojaId == lojaId)
            .OrderByDescending(a => a.Inicio)
            .FirstOrDefaultAsync(ct);
        return assinatura?.Situacao(hoje);
    }

    /// <summary>RN-05: só a loja com o plano cancelado fica de fora (sem assinatura ainda entra).</summary>
    public static bool PermiteLogin(SituacaoAssinatura? s) => s is null || Assinatura.PermiteLogin(s.Value);
}
