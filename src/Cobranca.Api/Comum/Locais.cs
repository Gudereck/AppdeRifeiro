using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

/// <summary>
/// Onde a mercadoria está: depósito da loja, estoque de cada vendedor e avariados (RN-48).
/// Cada loja tem um depósito e um avariados; se ainda não tiver (loja nova), eles são criados na hora.
/// </summary>
public static class Locais
{
    public static Task<LocalEstoque> DepositoAsync(CobrancaDbContext db, Guid lojaId, CancellationToken ct) =>
        ObterAsync(db, TipoLocalEstoque.Deposito, () => LocalEstoque.Deposito(lojaId), ct);

    public static Task<LocalEstoque> AvariadosAsync(CobrancaDbContext db, Guid lojaId, CancellationToken ct) =>
        ObterAsync(db, TipoLocalEstoque.Avariados, () => LocalEstoque.Avariados(lojaId), ct);

    /// <summary>De onde sai a mercadoria de quem vende: o estoque do vendedor, ou o depósito para o dono.</summary>
    public static async Task<LocalEstoque> DeQuemVendeAsync(CobrancaDbContext db, Guid usuarioId, bool ehVendedor, Guid lojaId, CancellationToken ct)
    {
        if (!ehVendedor) return await DepositoAsync(db, lojaId, ct);
        var meu = db.LocaisEstoque.Local.FirstOrDefault(l => l.ResponsavelId == usuarioId)
                  ?? await db.LocaisEstoque.FirstOrDefaultAsync(l => l.ResponsavelId == usuarioId, ct);
        if (meu is not null) return meu;
        var vendedor = await db.Usuarios.FirstAsync(u => u.Id == usuarioId, ct);
        meu = LocalEstoque.DoVendedor(vendedor);
        db.LocaisEstoque.Add(meu);
        return meu;
    }

    public static Task<LocalEstoque> DeQuemVendeAsync(CobrancaDbContext db, UsuarioLogado eu, CancellationToken ct) =>
        DeQuemVendeAsync(db, eu.Id, eu.EhVendedor, eu.LojaId, ct);

    private static async Task<LocalEstoque> ObterAsync(CobrancaDbContext db, TipoLocalEstoque tipo, Func<LocalEstoque> criar, CancellationToken ct)
    {
        // Olha também o que já foi criado nesta requisição e ainda não foi gravado.
        var local = db.LocaisEstoque.Local.FirstOrDefault(l => l.Tipo == tipo)
                    ?? await db.LocaisEstoque.FirstOrDefaultAsync(l => l.Tipo == tipo, ct);
        if (local is not null) return local;
        local = criar();
        db.LocaisEstoque.Add(local);
        return local;
    }

    /// <summary>Saldo de cada variação num local (quem vende só vê o que tem com ele).</summary>
    public static async Task<Dictionary<Guid, int>> SaldosNoLocalAsync(CobrancaDbContext db, Guid localId, IReadOnlyCollection<Guid> variacoes, CancellationToken ct) =>
        await db.MovimentosEstoque
            .Where(m => m.LocalId == localId && variacoes.Contains(m.VariacaoId))
            .GroupBy(m => m.VariacaoId)
            .Select(g => new { g.Key, Saldo = g.Sum(m => m.Quantidade) })
            .ToDictionaryAsync(x => x.Key, x => x.Saldo, ct);
}
