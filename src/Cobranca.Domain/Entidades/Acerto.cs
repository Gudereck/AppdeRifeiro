using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>
/// Acerto do consignado: o encontro de contas com o cliente. Um por venda consignada.
/// Guarda só o que foi decidido (vendido, brinde, desconto). Devolvido e valores são calculados.
/// </summary>
public class Acerto : EntidadeDaLoja
{
    public Guid VendaId { get; private set; }
    public DateTime RealizadoEm { get; private set; }
    public Guid RealizadoPorId { get; private set; }
    public decimal Desconto { get; private set; }
    public string? AssinaturaClienteUrl { get; private set; }

    private readonly List<AcertoItem> _itens = [];
    public IReadOnlyList<AcertoItem> Itens => _itens;

    public decimal ValorVendido => _itens.Sum(i => i.QuantidadeVendida * i.Item.PrecoUnitario);
    public decimal ValorAPagar => ValorVendido - Desconto;
    /// <summary>Quanto do que foi deixado o cliente ficou (indicador de eficiência).</summary>
    public decimal Eficiencia
    {
        get
        {
            var deixado = _itens.Sum(i => i.Item.Quantidade);
            return deixado == 0 ? 0 : (decimal)_itens.Sum(i => i.QuantidadeVendida) / deixado;
        }
    }

    private Acerto() { }

    internal Acerto(Guid id, Venda venda, DateTime realizadoEm, Guid realizadoPorId, IEnumerable<ResultadoItemAcerto> resultados, decimal desconto)
    {
        Id = id;
        LojaId = venda.LojaId;
        VendaId = venda.Id;
        RealizadoEm = realizadoEm;
        RealizadoPorId = realizadoPorId;

        var porItem = resultados.ToDictionary(r => r.Item.Id);
        Exigir(porItem.Count == venda.Itens.Count && venda.Itens.All(i => porItem.ContainsKey(i.Id)), "RN-20",
            "Informe o resultado de todos os itens deixados.");
        foreach (var item in venda.Itens)
        {
            var r = porItem[item.Id];
            _itens.Add(new AcertoItem(this, item, r.QuantidadeVendida, r.QuantidadeBrinde));
        }

        Exigir(desconto >= 0 && desconto <= ValorVendido, "RN-19", "O desconto vai de zero até o valor vendido.");
        Exigir(decimal.Round(desconto, 2) == desconto, "RN-21", "O desconto tem no máximo 2 casas decimais.");
        Desconto = desconto;
    }

    /// <summary>O que não foi vendido nem dado de brinde volta para o estoque do vendedor.</summary>
    public IReadOnlyList<MovimentoEstoque> GerarRetornos(LocalEstoque destino)
    {
        ExigirMesmaLoja(LojaId, destino, "RN-02");
        return _itens.Where(i => i.QuantidadeDevolvida > 0)
            .Select(i => MovimentoEstoque.Criar(LojaId, i.Item.VariacaoId, destino.Id, TipoMovimentoEstoque.RetornoAcerto,
                i.QuantidadeDevolvida, RealizadoPorId, acertoId: Id))
            .ToList();
    }

    public void RegistrarAssinatura(string url) => AssinaturaClienteUrl = url;
}

/// <summary>Resultado de um item no acerto. A quantidade devolvida é calculada.</summary>
public class AcertoItem : EntidadeDaLoja
{
    public Guid AcertoId { get; private set; }
    public Guid ItemVendaId { get; private set; }
    public int QuantidadeVendida { get; private set; }
    public int QuantidadeBrinde { get; private set; }
    /// <summary>O item deixado (produto, quantidade e preço vêm dele, não são copiados).</summary>
    public ItemVenda Item { get; private set; } = null!;

    public int QuantidadeDevolvida => Item.Quantidade - QuantidadeVendida - QuantidadeBrinde;

    private AcertoItem() { }

    internal AcertoItem(Acerto acerto, ItemVenda item, int vendida, int brinde)
    {
        Exigir(vendida >= 0 && brinde >= 0, "RN-20", "Quantidades não podem ser negativas.");
        Exigir(vendida + brinde <= item.Quantidade, "RN-20", "Vendido mais brinde passa do que foi deixado.");
        LojaId = acerto.LojaId;
        AcertoId = acerto.Id;
        ItemVendaId = item.Id;
        QuantidadeVendida = vendida;
        QuantidadeBrinde = brinde;
        Item = item;
    }
}
