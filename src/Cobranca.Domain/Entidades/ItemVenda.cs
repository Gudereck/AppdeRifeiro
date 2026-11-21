using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

public class ItemVenda : EntidadeDaLoja
{
    public Guid VendaId { get; private set; }
    /// <summary>Gravado junto da variação (o banco garante que combinam) para relatórios por produto.</summary>
    public Guid ProdutoId { get; private set; }
    public Guid VariacaoId { get; private set; }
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

    internal ItemVenda(Venda venda, Variacao variacao, int quantidade)
    {
        LojaId = venda.LojaId;
        VendaId = venda.Id;
        ProdutoId = variacao.ProdutoId;
        VariacaoId = variacao.Id;
        Quantidade = quantidade;
        PrecoUnitario = variacao.Preco;
    }

    internal void Registrar(Ocorrencia o)
    {
        var limite = o.Tipo == TipoOcorrencia.TrocaMesmoProduto ? Quantidade : Quantidade - QuantidadeDevolvida;
        Exigir(o.Quantidade <= limite, "RN-46", "Quantidade maior que a do item.");
        _ocorrencias.Add(o);
    }
}
