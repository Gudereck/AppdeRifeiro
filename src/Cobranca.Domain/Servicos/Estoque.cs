using Cobranca.Domain.Entidades;

namespace Cobranca.Domain.Servicos;

/// <summary>Saldos de estoque calculados a partir dos movimentos.</summary>
public static class Estoque
{
    /// <summary>RN-12: pode ficar negativo por causa das vendas offline.</summary>
    public static int Saldo(IEnumerable<MovimentoEstoque> movimentos, Guid produtoId, LocalEstoque local = LocalEstoque.Disponivel) =>
        movimentos.Where(m => m.ProdutoId == produtoId && m.Local == local).Sum(m => m.Quantidade);

    /// <summary>Saldo de uma variação (cor, tamanho, voltagem).</summary>
    public static int SaldoDaVariacao(IEnumerable<MovimentoEstoque> movimentos, Guid variacaoId, LocalEstoque local = LocalEstoque.Disponivel) =>
        movimentos.Where(m => m.VariacaoId == variacaoId && m.Local == local).Sum(m => m.Quantidade);

    /// <summary>RN-12: alerta de reposição no painel do dono.</summary>
    public static bool PrecisaReposicao(IEnumerable<MovimentoEstoque> movimentos, Guid produtoId) =>
        Saldo(movimentos, produtoId) <= 0;
}
