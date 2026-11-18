using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

public class ItemVenda : EntidadeDaLoja
{
    public Guid VendaId { get; private set; }
    public Guid ProdutoId { get; private set; }
    public int Quantidade { get; private set; }

    /// <summary>RN-17: preço congelado no momento da venda (fato da venda, não cópia do produto).</summary>
    public decimal PrecoUnitario { get; private set; }

    private readonly List<Ocorrencia> _ocorrencias = [];
    public IReadOnlyList<Ocorrencia> Ocorrencias => _ocorrencias;

    public decimal Subtotal => Quantidade * PrecoUnitario;

    /// <summary>Unidades que saíram da venda por devolução ou troca por outro produto.</summary>
    public int QuantidadeDevolvida =>
        _ocorrencias.Where(o => o.Tipo != TipoOcorrencia.TrocaMesmoProduto).Sum(o => o.Quantidade);

    private ItemVenda() { }

    internal ItemVenda(Venda venda, Produto produto, int quantidade)
    {
        LojaId = venda.LojaId;
        VendaId = venda.Id;
        ProdutoId = produto.Id;
        Quantidade = quantidade;
        PrecoUnitario = produto.Preco;
    }

    internal void Registrar(Ocorrencia o)
    {
        var limite = o.Tipo == TipoOcorrencia.TrocaMesmoProduto ? Quantidade : Quantidade - QuantidadeDevolvida;
        Exigir(o.Quantidade <= limite, "RN-46", "Quantidade maior que a do item.");
        _ocorrencias.Add(o);
    }
}
