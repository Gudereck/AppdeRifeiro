using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Servicos;

/// <summary>Saldos de estoque calculados a partir dos movimentos.</summary>
public static class Estoque
{
    /// <summary>Saldo de um produto num local. RN-12: pode ficar negativo por causa das vendas offline.</summary>
    public static int Saldo(IEnumerable<MovimentoEstoque> movimentos, Guid produtoId, Guid localId) =>
        movimentos.Where(m => m.ProdutoId == produtoId && m.LocalId == localId).Sum(m => m.Quantidade);

    /// <summary>Saldo somando vários locais (ex.: depósito + todos os vendedores).</summary>
    public static int Saldo(IEnumerable<MovimentoEstoque> movimentos, Guid produtoId, IEnumerable<LocalEstoque> locais)
    {
        var ids = locais.Select(l => l.Id).ToHashSet();
        return movimentos.Where(m => m.ProdutoId == produtoId && ids.Contains(m.LocalId)).Sum(m => m.Quantidade);
    }

    /// <summary>RN-12: alerta de reposição.</summary>
    public static bool PrecisaReposicao(IEnumerable<MovimentoEstoque> movimentos, Guid produtoId, Guid localId) =>
        Saldo(movimentos, produtoId, localId) <= 0;
}
