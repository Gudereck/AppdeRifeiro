using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

/// <summary>
/// Locais de estoque de cada loja. Depósito, avariados e o estoque de cada vendedor são criados
/// na primeira vez que alguém precisa deles (lojas antigas também funcionam).
/// Criar não grava: quem chamou grava junto com o resto, numa transação só.
/// </summary>
public static class Locais
{
    public static Task<LocalEstoque> Deposito(CobrancaDbContext db, Guid lojaId) =>
        Garantir(db, lojaId, l => l.Tipo == TipoLocalEstoque.Deposito && l.Ativo, () => LocalEstoque.Deposito(lojaId));

    public static Task<LocalEstoque> Avariados(CobrancaDbContext db, Guid lojaId) =>
        Garantir(db, lojaId, l => l.Tipo == TipoLocalEstoque.Avariados, () => LocalEstoque.Avariados(lojaId));

    public static Task<LocalEstoque> DoVendedor(CobrancaDbContext db, Usuario vendedor) =>
        Garantir(db, vendedor.LojaId, l => l.ResponsavelId == vendedor.Id, () => LocalEstoque.DoVendedor(vendedor));

    /// <summary>De onde sai (e para onde volta) a mercadoria de quem vende: o carro do vendedor ou o depósito, se for o dono.</summary>
    public static Task<LocalEstoque> DeQuemVende(CobrancaDbContext db, Usuario quem) =>
        quem.Perfil == PerfilUsuario.Vendedor ? DoVendedor(db, quem) : Deposito(db, quem.LojaId);

    private static async Task<LocalEstoque> Garantir(CobrancaDbContext db, Guid lojaId,
        System.Linq.Expressions.Expression<Func<LocalEstoque, bool>> filtro, Func<LocalEstoque> criar)
    {
        // Primeiro o que já foi criado nesta mesma requisição (ainda não gravado), depois o banco.
        var naMemoria = db.LocaisEstoque.Local.Where(l => l.LojaId == lojaId).FirstOrDefault(filtro.Compile());
        if (naMemoria is not null) return naMemoria;

        var existente = await db.LocaisEstoque.IgnoreQueryFilters()
            .Where(l => l.LojaId == lojaId).OrderBy(l => l.CriadoEm).FirstOrDefaultAsync(filtro);
        if (existente is not null) return existente;

        var novo = criar();
        db.LocaisEstoque.Add(novo);
        return novo;
    }
}
