using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

/// <summary>Consultas usadas por várias áreas. Todas passam pelo filtro por loja (RN-02).</summary>
public static class Consultas
{
    /// <summary>RN-16: o vendedor só enxerga os próprios clientes; o dono, todos.</summary>
    public static IQueryable<Cliente> ClientesVisiveis(this CobrancaDbContext db, Sessao eu) =>
        eu.EhDono ? db.Clientes : db.Clientes.Where(c => c.VendedorId == eu.UsuarioId);

    /// <summary>Vendas dos clientes que a pessoa enxerga.</summary>
    public static IQueryable<Venda> VendasVisiveis(this CobrancaDbContext db, Sessao eu) =>
        eu.EhDono ? db.Vendas : db.Vendas.Where(v => db.Clientes.Any(c => c.Id == v.ClienteId && c.VendedorId == eu.UsuarioId));

    /// <summary>Venda com tudo o que as regras precisam: itens, ocorrências, parcelas, pagamentos, descontos e acerto.</summary>
    public static IQueryable<Venda> Completas(this IQueryable<Venda> vendas) => vendas
        .Include(v => v.Itens).ThenInclude(i => i.Ocorrencias)
        .Include(v => v.Parcelas).ThenInclude(p => p.Pagamentos)
        .Include(v => v.Parcelas).ThenInclude(p => p.Descontos)
        .Include(v => v.Acerto).ThenInclude(a => a!.Itens).ThenInclude(ai => ai.Item)
        .AsSplitQuery();

    /// <summary>Parcelas (com pagamentos e descontos) de um conjunto de vendas, para calcular saldos.</summary>
    public static IQueryable<Parcela> ParcelasComValores(this CobrancaDbContext db) =>
        db.Parcelas.Include(p => p.Pagamentos).Include(p => p.Descontos).AsSplitQuery();

    /// <summary>Nomes das pessoas (dono e vendedores) por id, para mostrar nas respostas.</summary>
    public static async Task<Dictionary<Guid, string>> NomesDeUsuarios(this CobrancaDbContext db) =>
        await db.Usuarios.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Nome);
}
