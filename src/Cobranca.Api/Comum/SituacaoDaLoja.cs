using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

public static class SituacaoDaLoja
{
    /// <summary>
    /// RN-03: situação pela assinatura aberta da loja (ou a mais recente, se todas foram canceladas).
    /// Loja sem nenhuma assinatura conta como cancelada: não tem contrato.
    /// </summary>
    public static async Task<SituacaoAssinatura> Calcular(CobrancaDbContext db, Guid lojaId, DateOnly hoje)
    {
        var assinatura = await db.Assinaturas
            .Include(a => a.Mensalidades)
            .Where(a => a.LojaId == lojaId)
            .OrderBy(a => a.CanceladaEm == null ? 0 : 1)
            .ThenByDescending(a => a.Inicio)
            .FirstOrDefaultAsync();
        return assinatura?.Situacao(hoje) ?? SituacaoAssinatura.Cancelada;
    }

    public static bool PermiteLogin(SituacaoAssinatura s) => Assinatura.PermiteLogin(s);
}
