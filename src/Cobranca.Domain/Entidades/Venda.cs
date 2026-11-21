using Cobranca.Domain.Comum;
using Cobranca.Domain.Servicos;

namespace Cobranca.Domain.Entidades;

/// <summary>Item a vender: a variação (cor/tamanho) e a quantidade.</summary>
public record ItemNovo(Variacao Variacao, int Quantidade)
{
    /// <summary>Atalho para produto sem cor nem tamanho (usa a variação padrão).</summary>
    public ItemNovo(Produto produto, int quantidade)
        : this(produto.Padrao ?? throw new RegraDeNegocioException("RN-17", $"Escolha a cor/tamanho de {produto.Nome}."), quantidade) { }
}

/// <summary>Resultado de um item no acerto do consignado.</summary>
public record ResultadoItemAcerto(ItemVenda Item, int QuantidadeVendida, int QuantidadeBrinde = 0);

/// <summary>
/// Seção 5: vendas.
/// Crediário: fecha na hora e já nasce com parcelas.
/// Consignado: a mercadoria fica com o cliente até o <see cref="Acerto"/>; só então nascem as parcelas.
/// Total, valor parcelado e situação são calculados (3ª forma normal): nada disso é gravado.
/// </summary>
public class Venda : EntidadeDaLoja
{
    public ModalidadeVenda Modalidade { get; private set; }
    public Guid ClienteId { get; private set; }
    /// <summary>Quem vendeu. Fica mesmo se o cliente mudar de vendedor depois.</summary>
    public Guid VendedorId { get; private set; }
    public DateTime CriadaEm { get; private set; }
    /// <summary>Só no crediário.</summary>
    public decimal Entrada { get; private set; }
    /// <summary>Só no consignado: quando o vendedor deve voltar para o acerto.</summary>
    public DateOnly? PrevisaoAcerto { get; private set; }
    public string? AssinaturaClienteUrl { get; private set; }

    private readonly List<ItemVenda> _itens = [];
    public IReadOnlyList<ItemVenda> Itens => _itens;

    private readonly List<Parcela> _parcelas = [];
    public IReadOnlyList<Parcela> Parcelas => _parcelas;

    public Acerto? Acerto { get; private set; }

    /// <summary>RN-18. No consignado, só conta o que o cliente ficou no acerto.</summary>
    public decimal Total => Modalidade == ModalidadeVenda.Crediario
        ? _itens.Sum(i => i.Subtotal)
        : Acerto?.ValorVendido ?? 0m;

    /// <summary>RN-19. O que vira parcela.</summary>
    public decimal ValorParcelado => Modalidade == ModalidadeVenda.Crediario
        ? Total - Entrada
        : Acerto?.ValorAPagar ?? 0m;

    /// <summary>RN-24 e RN-53.</summary>
    public SituacaoVenda Situacao
    {
        get
        {
            if (Modalidade == ModalidadeVenda.Consignado && Acerto is null) return SituacaoVenda.AguardandoAcerto;
            var tudoVoltou = Modalidade == ModalidadeVenda.Consignado
                ? Acerto!.Itens.All(i => i.QuantidadeVendida == 0)
                : _itens.All(i => i.QuantidadeDevolvida >= i.Quantidade);
            if (tudoVoltou) return SituacaoVenda.Devolvida;
            return _parcelas.All(p => p.Status is StatusParcela.Paga) ? SituacaoVenda.Quitada : SituacaoVenda.Ativa;
        }
    }

    private Venda() { }

    /// <summary>Crediário: venda fechada com entrada e parcelas.</summary>
    public static Venda Criar(
        Guid id, SituacaoAssinatura situacaoDaLoja, Cliente cliente, Guid vendedorId, DateTime criadaEm,
        IEnumerable<ItemNovo> itens, decimal entrada,
        FrequenciaParcelas frequencia, int quantidadeParcelas, DateOnly primeiroVencimento)
    {
        var venda = Iniciar(id, ModalidadeVenda.Crediario, situacaoDaLoja, cliente, vendedorId, criadaEm, itens);
        Exigir(entrada >= 0 && entrada < venda.Total, "RN-19", "A entrada é maior ou igual a zero e menor que o total.");
        venda.Entrada = entrada;
        venda.GerarParcelas(venda.ValorParcelado, quantidadeParcelas, frequencia, primeiroVencimento);
        return venda;
    }

    /// <summary>Consignado: deixa a mercadoria com o cliente até a data de acerto.</summary>
    public static Venda CriarConsignado(
        Guid id, SituacaoAssinatura situacaoDaLoja, Cliente cliente, Guid vendedorId, DateTime criadaEm,
        IEnumerable<ItemNovo> itens, DateOnly previsaoAcerto)
    {
        var venda = Iniciar(id, ModalidadeVenda.Consignado, situacaoDaLoja, cliente, vendedorId, criadaEm, itens);
        Exigir(previsaoAcerto >= DateOnly.FromDateTime(criadaEm), "RN-20", "A previsão de acerto não pode ser no passado.");
        venda.PrevisaoAcerto = previsaoAcerto;
        return venda;
    }

    private static Venda Iniciar(Guid id, ModalidadeVenda modalidade, SituacaoAssinatura situacaoDaLoja, Cliente cliente,
        Guid vendedorId, DateTime criadaEm, IEnumerable<ItemNovo> itens)
    {
        Exigir(Assinatura.PermiteVendas(situacaoDaLoja), "RN-04", "A assinatura da loja não permite criar vendas.");

        var venda = new Venda
        {
            Id = id, Modalidade = modalidade, LojaId = cliente.LojaId, ClienteId = cliente.Id,
            VendedorId = vendedorId, CriadaEm = criadaEm,
        };

        foreach (var grupo in itens.GroupBy(i => i.Variacao))
        {
            var variacao = grupo.Key;
            ExigirMesmaLoja(venda.LojaId, variacao, "RN-02");
            Exigir(variacao.PodeVender, "RN-13", $"{variacao.NomeCompleto} está fora do catálogo.");
            Exigir(grupo.All(i => i.Quantidade >= 1), "RN-17", "A quantidade de cada item é pelo menos 1.");
            venda._itens.Add(new ItemVenda(venda, variacao, grupo.Sum(i => i.Quantidade)));
        }

        Exigir(venda._itens.Count > 0, "RN-17", "Uma venda tem pelo menos 1 item.");
        return venda;
    }

    private void GerarParcelas(decimal valor, int quantidade, FrequenciaParcelas frequencia, DateOnly primeiroVencimento)
    {
        foreach (var p in CalculadoraParcelas.Calcular(valor, quantidade, frequencia, primeiroVencimento))
            _parcelas.Add(new Parcela(this, p.Numero, p.Vencimento, p.Valor));
    }

    /// <summary>
    /// Acerto do consignado: define o que o cliente ficou e o que ganhou de brinde; o resto volta.
    /// O valor a pagar vira parcela(s): a primeira vence no dia do acerto, para receber na hora.
    /// O que ficar sem pagar é a dívida do cliente ("rebote"), cobrada como qualquer parcela.
    /// </summary>
    public Acerto Acertar(Guid acertoId, DateTime realizadoEm, Guid realizadoPorId, IEnumerable<ResultadoItemAcerto> resultados,
        decimal desconto = 0m, int quantidadeParcelas = 1, FrequenciaParcelas frequencia = FrequenciaParcelas.Mensal)
    {
        Exigir(Modalidade == ModalidadeVenda.Consignado, "RN-20", "Só a venda consignada tem acerto.");
        Exigir(Acerto is null, "RN-20", "Esta venda já foi acertada.");

        Acerto = new Acerto(acertoId, this, realizadoEm, realizadoPorId, resultados, desconto);
        if (Acerto.ValorAPagar > 0)
            GerarParcelas(Acerto.ValorAPagar, quantidadeParcelas, frequencia, DateOnly.FromDateTime(realizadoEm));
        return Acerto;
    }

    /// <summary>RN-11: a mercadoria sai do estoque de quem vendeu (um movimento por item). Gravar junto com a venda.</summary>
    public IReadOnlyList<MovimentoEstoque> GerarSaidasDeEstoque(LocalEstoque origem)
    {
        ExigirMesmaLoja(LojaId, origem, "RN-02");
        return _itens.Select(i => MovimentoEstoque.Criar(LojaId, i.VariacaoId, origem.Id, TipoMovimentoEstoque.Venda,
            -i.Quantidade, VendedorId, itemVendaId: i.Id)).ToList();
    }

    public void RegistrarAssinatura(string url) => AssinaturaClienteUrl = url;
}
