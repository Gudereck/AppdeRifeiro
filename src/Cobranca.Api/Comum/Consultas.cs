using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

public record SaldoEstoque(int Disponivel, int Avariado)
{
    public static readonly SaldoEstoque Zero = new(0, 0);
}

/// <summary>Consultas usadas por mais de um grupo de endpoints.</summary>
public static class Consultas
{
    /// <summary>
    /// RN-03: situação calculada pela assinatura aberta (ou a mais recente, se todas foram canceladas).
    /// Loja sem assinatura conta como cancelada: não loga nem vende até o administrador criar uma.
    /// </summary>
    public static async Task<SituacaoAssinatura> SituacaoDaLojaAsync(CobrancaDbContext db, Guid lojaId, DateOnly hoje, CancellationToken ct = default)
    {
        var assinatura = await db.Assinaturas
            .Include(a => a.Mensalidades)
            .Where(a => a.LojaId == lojaId)
            .OrderBy(a => a.CanceladaEm != null)
            .ThenByDescending(a => a.Inicio)
            .FirstOrDefaultAsync(ct);
        return assinatura?.Situacao(hoje) ?? SituacaoAssinatura.Cancelada;
    }

    /// <summary>Saldo de cada produto = soma dos movimentos (RN-11, RN-12, RN-48), calculado no banco.</summary>
    public static async Task<Dictionary<Guid, SaldoEstoque>> SaldosAsync(CobrancaDbContext db, IReadOnlyCollection<Guid>? produtos = null, CancellationToken ct = default)
    {
        var consulta = db.MovimentosEstoque.AsQueryable();
        if (produtos is not null) consulta = consulta.Where(m => produtos.Contains(m.ProdutoId));

        var somas = await consulta
            .GroupBy(m => m.ProdutoId)
            .Select(g => new
            {
                ProdutoId = g.Key,
                Disponivel = g.Where(m => m.Local == LocalEstoque.Disponivel).Sum(m => m.Quantidade),
                Avariado = g.Where(m => m.Local == LocalEstoque.Avariado).Sum(m => m.Quantidade),
            })
            .ToListAsync(ct);
        return somas.ToDictionary(s => s.ProdutoId, s => new SaldoEstoque(s.Disponivel, s.Avariado));
    }

    /// <summary>Saldo de cada variação (cor, tamanho, voltagem), calculado no banco.</summary>
    public static async Task<Dictionary<Guid, SaldoEstoque>> SaldosPorVariacaoAsync(CobrancaDbContext db, IReadOnlyCollection<Guid> produtos, CancellationToken ct = default)
    {
        var somas = await db.MovimentosEstoque
            .Where(m => produtos.Contains(m.ProdutoId))
            .GroupBy(m => m.VariacaoId)
            .Select(g => new
            {
                VariacaoId = g.Key,
                Disponivel = g.Where(m => m.Local == LocalEstoque.Disponivel).Sum(m => m.Quantidade),
                Avariado = g.Where(m => m.Local == LocalEstoque.Avariado).Sum(m => m.Quantidade),
            })
            .ToListAsync(ct);
        return somas.ToDictionary(s => s.VariacaoId, s => new SaldoEstoque(s.Disponivel, s.Avariado));
    }

    /// <summary>Venda completa: itens (com ocorrências, para a situação) e parcelas com pagamentos.</summary>
    public static IQueryable<Venda> VendasCompletas(CobrancaDbContext db) =>
        db.Vendas
            .Include(v => v.Itens).ThenInclude(i => i.Ocorrencias)
            .Include(v => v.Parcelas).ThenInclude(p => p.Pagamentos)
            .AsSplitQuery();

    /// <summary>
    /// RN-16/RN-33: o vendedor só enxerga os clientes dele (e as vendas desses clientes);
    /// o dono enxerga a loja inteira.
    /// </summary>
    public static IQueryable<Cliente> ClientesVisiveis(CobrancaDbContext db, UsuarioLogado eu) =>
        eu.EhDono ? db.Clientes : db.Clientes.Where(c => c.VendedorId == eu.Id);

    public static IQueryable<Venda> VendasVisiveis(IQueryable<Venda> vendas, CobrancaDbContext db, UsuarioLogado eu) =>
        eu.EhDono ? vendas : vendas.Where(v => db.Clientes.Any(c => c.Id == v.ClienteId && c.VendedorId == eu.Id));
}
