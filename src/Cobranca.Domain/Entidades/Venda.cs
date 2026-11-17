using Cobranca.Domain.Comum;
using Cobranca.Domain.Servicos;

namespace Cobranca.Domain.Entidades;

public record ItemNovo(Produto Produto, int Quantidade);

/// <summary>Seção 5: vendas e parcelas.</summary>
public class Venda : EntidadeDaLoja
{
    public Guid ClienteId { get; private set; }
    public Guid VendedorId { get; private set; }
    public DateTime CriadaEm { get; private set; }
    public decimal Entrada { get; private set; }
    public FrequenciaParcelas Frequencia { get; private set; }
    public StatusVenda Status { get; private set; } = StatusVenda.Ativa;

    private readonly List<ItemVenda> _itens = [];
    public IReadOnlyList<ItemVenda> Itens => _itens;

    private readonly List<Parcela> _parcelas = [];
    public IReadOnlyList<Parcela> Parcelas => _parcelas;

    /// <summary>RN-18</summary>
    public decimal Total => _itens.Sum(i => i.Subtotal);

    /// <summary>RN-19</summary>
    public decimal ValorParcelado => Total - Entrada;

    private Venda() { }

    public static Venda Criar(
        Guid id, Loja loja, Cliente cliente, Guid vendedorId, DateTime criadaEm,
        IEnumerable<ItemNovo> itens, decimal entrada,
        FrequenciaParcelas frequencia, int quantidadeParcelas, DateOnly primeiroVencimento)
    {
        if (!loja.PodeCriarVendas)
            throw new RegraDeNegocioException("RN-04", "A assinatura da loja não permite criar vendas.");

        var venda = new Venda
        {
            Id = id,
            LojaId = loja.Id,
            ClienteId = cliente.Id,
            VendedorId = vendedorId,
            CriadaEm = criadaEm,
            Frequencia = frequencia,
        };

        foreach (var item in itens)
        {
            if (item.Quantidade < 1)
                throw new RegraDeNegocioException("RN-17", "A quantidade de cada item é pelo menos 1.");
            venda._itens.Add(new ItemVenda(venda, item.Produto, item.Quantidade));
            item.Produto.BaixarEstoque(item.Quantidade); // RN-11
        }

        if (venda._itens.Count == 0)
            throw new RegraDeNegocioException("RN-17", "Uma venda tem pelo menos 1 item.");

        if (entrada < 0 || entrada >= venda.Total)
            throw new RegraDeNegocioException("RN-19", "A entrada é maior ou igual a zero e menor que o total.");
        venda.Entrada = entrada;

        foreach (var p in CalculadoraParcelas.Calcular(venda.ValorParcelado, quantidadeParcelas, frequencia, primeiroVencimento))
            venda._parcelas.Add(new Parcela(venda, p.Numero, p.Vencimento, p.Valor));

        return venda;
    }

    /// <summary>RN-24: quitada quando todas as parcelas estão pagas.</summary>
    internal void AtualizarStatus()
    {
        if (Status == StatusVenda.Ativa && _parcelas.All(p => p.Status == StatusParcela.Paga))
            Status = StatusVenda.Quitada;
    }
}
