using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Servicos;

/// <summary>Saldos de estoque calculados a partir dos movimentos. O estoque é por variação (cor/tamanho).</summary>
public static class Estoque
{
    /// <summary>Saldo de uma variação num local. RN-12: pode ficar negativo por causa das vendas offline.</summary>
    public static int Saldo(IEnumerable<MovimentoEstoque> movimentos, Guid variacaoId, Guid localId) =>
        movimentos.Where(m => m.VariacaoId == variacaoId && m.LocalId == localId).Sum(m => m.Quantidade);

    /// <summary>Saldo somando vários locais (ex.: depósito + todos os vendedores).</summary>
    public static int Saldo(IEnumerable<MovimentoEstoque> movimentos, Guid variacaoId, IEnumerable<LocalEstoque> locais)
    {
        var ids = locais.Select(l => l.Id).ToHashSet();
        return movimentos.Where(m => m.VariacaoId == variacaoId && ids.Contains(m.LocalId)).Sum(m => m.Quantidade);
    }

    /// <summary>Saldo do produto inteiro num local: soma de todas as cores e tamanhos.</summary>
    public static int SaldoDoProduto(IEnumerable<MovimentoEstoque> movimentos, Produto produto, Guid localId)
    {
        var ids = produto.Variacoes.Select(v => v.Id).ToHashSet();
        return movimentos.Where(m => ids.Contains(m.VariacaoId) && m.LocalId == localId).Sum(m => m.Quantidade);
    }

    /// <summary>RN-12: alerta de reposição.</summary>
    public static bool PrecisaReposicao(IEnumerable<MovimentoEstoque> movimentos, Guid variacaoId, Guid localId) =>
        Saldo(movimentos, variacaoId, localId) <= 0;
}
