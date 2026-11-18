using Cobranca.Domain.Comum;
using Cobranca.Domain.Servicos;

namespace Cobranca.Domain.Entidades;

public record ItemNovo(Produto Produto, int Quantidade);

/// <summary>
/// Seção 5: vendas e parcelas.
/// Total, valor parcelado e situação são calculados (3ª forma normal): nada disso é gravado.
/// </summary>
public class Venda : EntidadeDaLoja
{
    public Guid ClienteId { get; private set; }
    /// <summary>Quem vendeu. Fica mesmo se o cliente mudar de vendedor depois.</summary>
    public Guid VendedorId { get; private set; }
    public DateTime CriadaEm { get; private set; }
    public decimal Entrada { get; private set; }
    public FrequenciaParcelas Frequencia { get; private set; }

    private readonly List<ItemVenda> _itens = [];
    public IReadOnlyList<ItemVenda> Itens => _itens;

    private readonly List<Parcela> _parcelas = [];
    public IReadOnlyList<Parcela> Parcelas => _parcelas;

    /// <summary>RN-18</summary>
    public decimal Total => _itens.Sum(i => i.Subtotal);

    /// <summary>RN-19</summary>
    public decimal ValorParcelado => Total - Entrada;

    /// <summary>RN-24 e RN-53.</summary>
    public SituacaoVenda Situacao =>
        _itens.Count > 0 && _itens.All(i => i.QuantidadeDevolvida >= i.Quantidade) ? SituacaoVenda.Devolvida
        : _parcelas.Count > 0 && _parcelas.All(p => p.Status == StatusParcela.Paga) ? SituacaoVenda.Quitada
        : SituacaoVenda.Ativa;

    private Venda() { }

    public static Venda Criar(
        Guid id, SituacaoAssinatura situacaoDaLoja, Cliente cliente, Guid vendedorId, DateTime criadaEm,
        IEnumerable<ItemNovo> itens, decimal entrada,
        FrequenciaParcelas frequencia, int quantidadeParcelas, DateOnly primeiroVencimento)
    {
        Exigir(Assinatura.PermiteVendas(situacaoDaLoja), "RN-04", "A assinatura da loja não permite criar vendas.");

        var venda = new Venda
        {
            Id = id,
            LojaId = cliente.LojaId,
            ClienteId = cliente.Id,
            VendedorId = vendedorId,
            CriadaEm = criadaEm,
            Frequencia = frequencia,
        };

        foreach (var grupo in itens.GroupBy(i => i.Produto))
        {
            var produto = grupo.Key;
            var quantidade = grupo.Sum(i => i.Quantidade);
            ExigirMesmaLoja(venda.LojaId, produto, "RN-02");
            Exigir(produto.Ativo, "RN-13", $"O produto {produto.Nome} está fora do catálogo.");
            Exigir(grupo.All(i => i.Quantidade >= 1), "RN-17", "A quantidade de cada item é pelo menos 1.");
            venda._itens.Add(new ItemVenda(venda, produto, quantidade));
        }

        Exigir(venda._itens.Count > 0, "RN-17", "Uma venda tem pelo menos 1 item.");
        Exigir(entrada >= 0 && entrada < venda.Total, "RN-19", "A entrada é maior ou igual a zero e menor que o total.");
        venda.Entrada = entrada;

        foreach (var p in CalculadoraParcelas.Calcular(venda.ValorParcelado, quantidadeParcelas, frequencia, primeiroVencimento))
            venda._parcelas.Add(new Parcela(venda, p.Numero, p.Vencimento, p.Valor));

        return venda;
    }

    /// <summary>RN-11: um movimento de saída por item. Gravar junto com a venda.</summary>
    public IReadOnlyList<MovimentoEstoque> GerarSaidasDeEstoque() =>
        _itens.Select(i => MovimentoEstoque.SaidaPorVenda(i, VendedorId)).ToList();
}
