using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

/// <summary>Cuidados comuns a todo lançamento (venda, acerto, pagamento, desconto, despesa).</summary>
public static class Lancamentos
{
    /// <summary>
    /// Quando o lançamento aconteceu. Pode vir do celular (feito sem internet, RN-40), mas nunca no futuro.
    /// Sem data, vale agora.
    /// </summary>
    public static DateTime Quando(this TimeProvider relogio, DateTimeOffset? informado)
    {
        var agora = relogio.GetUtcNow();
        if (informado is null) return agora.UtcDateTime;
        if (informado > agora.AddMinutes(5)) throw new RegraDeNegocioException("RN-40", "A data do lançamento não pode estar no futuro.");
        return informado.Value.UtcDateTime;
    }

    /// <summary>Período já fechado pelo dono não aceita lançamento novo daquela pessoa naquela data.</summary>
    public static async Task ExigirPeriodoAberto(CobrancaDbContext db, Guid usuarioId, DateOnly data)
    {
        var fechamentos = await db.Fechamentos.AsNoTracking()
            .Where(f => f.VendedorId == usuarioId && f.Inicio <= data && f.Fim >= data).ToListAsync();
        Fechamento.ExigirAberto(fechamentos, usuarioId, data);
    }

    /// <summary>
    /// Marca como novos os registros que o domínio criou dentro de outro (ex.: parcelas do acerto, pagamento da parcela).
    /// Os ids vêm prontos do domínio, então o EF precisa ser avisado de que são inserções.
    /// </summary>
    public static void Novos(this CobrancaDbContext db, params IEnumerable<object> registros)
    {
        foreach (var r in registros)
            if (db.Entry(r).State == EntityState.Detached) db.Add(r);
    }

    /// <summary>
    /// Faz a gravação conferir a versão da linha: se outra pessoa mexeu nela ao mesmo tempo
    /// (ex.: dois pagamentos na mesma parcela), a segunda gravação falha em vez de passar do saldo.
    /// </summary>
    public static void TravarVersao(this CobrancaDbContext db, object registro) =>
        db.Entry(registro).State = db.Entry(registro).State == EntityState.Unchanged ? EntityState.Modified : db.Entry(registro).State;
}
