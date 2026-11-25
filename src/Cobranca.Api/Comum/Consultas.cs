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

    /// <summary>
    /// Saldo de cada produto = soma dos movimentos (RN-11, RN-12, RN-48), calculado no banco.
    /// Disponível: tudo o que a loja tem fora dos avariados (depósito e estoque dos vendedores).
    /// </summary>
    public static async Task<Dictionary<Guid, SaldoEstoque>> SaldosAsync(CobrancaDbContext db, IReadOnlyCollection<Guid>? produtos = null, CancellationToken ct = default)
    {
        var somas = await Movimentos(db, produtos)
            .GroupBy(x => x.ProdutoId)
            .Select(g => new
            {
                Id = g.Key,
                Disponivel = g.Sum(x => x.Tipo == TipoLocalEstoque.Avariados ? 0 : x.Quantidade),
                Avariado = g.Sum(x => x.Tipo == TipoLocalEstoque.Avariados ? x.Quantidade : 0),
            })
            .ToListAsync(ct);
        return somas.ToDictionary(s => s.Id, s => new SaldoEstoque(s.Disponivel, s.Avariado));
    }

    /// <summary>Saldo de cada variação (cor/tamanho), calculado no banco.</summary>
    public static async Task<Dictionary<Guid, SaldoEstoque>> SaldosPorVariacaoAsync(CobrancaDbContext db, IReadOnlyCollection<Guid> produtos, CancellationToken ct = default)
    {
        var somas = await Movimentos(db, produtos)
            .GroupBy(x => x.VariacaoId)
            .Select(g => new
            {
                Id = g.Key,
                Disponivel = g.Sum(x => x.Tipo == TipoLocalEstoque.Avariados ? 0 : x.Quantidade),
                Avariado = g.Sum(x => x.Tipo == TipoLocalEstoque.Avariados ? x.Quantidade : 0),
            })
            .ToListAsync(ct);
        return somas.ToDictionary(s => s.Id, s => new SaldoEstoque(s.Disponivel, s.Avariado));
    }

    // Classe com init (e não construtor): o EF só consegue continuar a consulta (GroupBy) sobre projeções assim.
    private class MovimentoComLocal
    {
        public Guid ProdutoId { get; init; }
        public Guid VariacaoId { get; init; }
        public TipoLocalEstoque Tipo { get; init; }
        public int Quantidade { get; init; }
    }

    private static IQueryable<MovimentoComLocal> Movimentos(CobrancaDbContext db, IReadOnlyCollection<Guid>? produtos)
    {
        var consulta =
            from m in db.MovimentosEstoque
            join v in db.Variacoes on m.VariacaoId equals v.Id
            join l in db.LocaisEstoque on m.LocalId equals l.Id
            select new MovimentoComLocal { ProdutoId = v.ProdutoId, VariacaoId = m.VariacaoId, Tipo = l.Tipo, Quantidade = m.Quantidade };
        return produtos is null ? consulta : consulta.Where(x => produtos.Contains(x.ProdutoId));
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
