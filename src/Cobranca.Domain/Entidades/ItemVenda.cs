using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

public class ItemVenda : EntidadeDaLoja
{
    public Guid VendaId { get; private set; }
    public Guid ProdutoId { get; private set; }
    public int Quantidade { get; private set; }

    /// <summary>RN-17: preço congelado no momento da venda.</summary>
    public decimal PrecoUnitario { get; private set; }

    public decimal Subtotal => Quantidade * PrecoUnitario;

    private ItemVenda() { }

    internal ItemVenda(Venda venda, Produto produto, int quantidade)
    {
        LojaId = venda.LojaId;
        VendaId = venda.Id;
        ProdutoId = produto.Id;
        Quantidade = quantidade;
        PrecoUnitario = produto.Preco;
    }
}
