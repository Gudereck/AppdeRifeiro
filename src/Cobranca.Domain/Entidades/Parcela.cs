using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>
/// Seção 6: o que o cliente deve, no crediário (parcelas da venda) e no consignado (o que ficou do acerto).
/// Valor pago, descontos, saldo, status e atraso são calculados (nada disso é gravado).
/// A perda ("mamão": dívida que não vai ser paga) é um fato registrado, com data e responsável.
/// </summary>
public class Parcela : EntidadeDaLoja
{
    public Guid VendaId { get; private set; }
    public int Numero { get; private set; }
    public DateOnly Vencimento { get; private set; }
    public decimal Valor { get; private set; }
    public DateTime? PerdaRegistradaEm { get; private set; }
    public Guid? PerdaRegistradaPorId { get; private set; }

    private readonly List<Pagamento> _pagamentos = [];
    public IReadOnlyList<Pagamento> Pagamentos => _pagamentos;

    private readonly List<DescontoParcela> _descontos = [];
    public IReadOnlyList<DescontoParcela> Descontos => _descontos;

    /// <summary>RN-26</summary>
    public decimal ValorPago => _pagamentos.Sum(p => p.Valor);
    public decimal ValorDescontado => _descontos.Sum(d => d.Valor);
    public decimal Saldo => Valor - ValorPago - ValorDescontado;
    public bool Perdida => PerdaRegistradaEm.HasValue;

    /// <summary>RN-27</summary>
    public StatusParcela Status =>
        Saldo <= 0 ? StatusParcela.Paga
        : Perdida ? StatusParcela.Perdida
        : ValorPago + ValorDescontado == 0 ? StatusParcela.Aberta
        : StatusParcela.Parcial;

    private Parcela() { }

    internal Parcela(Venda venda, int numero, DateOnly vencimento, decimal valor)
    {
        LojaId = venda.LojaId;
        VendaId = venda.Id;
        Numero = numero;
        Vencimento = vencimento;
        Valor = valor;
    }

    /// <summary>RN-28: calculado, nunca gravado. Parcela dada como perda sai da cobrança.</summary>
    public bool EstaAtrasada(DateOnly hoje) => !Perdida && Vencimento < hoje && Saldo > 0;

    public int DiasDeAtraso(DateOnly hoje) =>
        EstaAtrasada(hoje) ? hoje.DayNumber - Vencimento.DayNumber : 0;

    /// <summary>RN-25 e RN-26. Pagamento dividido em várias formas = vários pagamentos.</summary>
    public Pagamento RegistrarPagamento(Guid id, decimal valor, FormaPagamento forma, DateTime recebidoEm, Guid recebidoPorId,
        string? fotoReciboUrl = null)
    {
        Exigir(!Perdida, "RN-26", "Esta dívida foi dada como perda. Desfaça a perda antes de receber.");
        Exigir(valor > 0, "RN-25", "O valor do pagamento deve ser maior que zero.");
        Exigir(decimal.Round(valor, 2) == valor, "RN-21", "O valor tem no máximo 2 casas decimais.");
        // TODO (dúvida em aberto "Pagamento a mais"): hoje recusa; a suposição é abater a próxima parcela.
        Exigir(valor <= Saldo, "RN-26", "O pagamento não pode passar do saldo da parcela.");

        var pagamento = new Pagamento(id, this, valor, forma, recebidoEm, recebidoPorId, fotoReciboUrl);
        _pagamentos.Add(pagamento);
        return pagamento;
    }

    /// <summary>Abatimento negociado na cobrança (não é dinheiro recebido).</summary>
    public DescontoParcela ConcederDesconto(decimal valor, string motivo, DateTime quando, Guid concedidoPorId)
    {
        Exigir(!Perdida, "RN-26", "Esta dívida foi dada como perda.");
        Exigir(valor > 0 && valor <= Saldo, "RN-26", "O desconto vai de zero até o saldo da parcela.");
        Exigir(decimal.Round(valor, 2) == valor, "RN-21", "O desconto tem no máximo 2 casas decimais.");
        var desconto = new DescontoParcela(this, valor, motivo, quando, concedidoPorId);
        _descontos.Add(desconto);
        return desconto;
    }

    /// <summary>Dá a dívida como perdida: sai da rota e da cobrança, e conta como prejuízo.</summary>
    public void RegistrarPerda(DateTime quando, Guid porId)
    {
        Exigir(Saldo > 0, "RN-26", "Não há saldo para dar como perda.");
        Exigir(!Perdida, "RN-26", "A perda já foi registrada.");
        PerdaRegistradaEm = quando;
        PerdaRegistradaPorId = porId;
    }

    /// <summary>Só o dono desfaz: a dívida volta para a cobrança.</summary>
    public void DesfazerPerda()
    {
        PerdaRegistradaEm = null;
        PerdaRegistradaPorId = null;
    }
}

/// <summary>Desconto concedido numa parcela (abatimento negociado).</summary>
public class DescontoParcela : EntidadeDaLoja
{
    public Guid ParcelaId { get; private set; }
    public decimal Valor { get; private set; }
    public string Motivo { get; private set; } = "";
    public DateTime ConcedidoEm { get; private set; }
    public Guid ConcedidoPorId { get; private set; }

    private DescontoParcela() { }

    internal DescontoParcela(Parcela parcela, decimal valor, string motivo, DateTime concedidoEm, Guid concedidoPorId)
    {
        LojaId = parcela.LojaId;
        ParcelaId = parcela.Id;
        Valor = valor;
        Motivo = motivo.Trim();
        ConcedidoEm = concedidoEm;
        ConcedidoPorId = concedidoPorId;
    }
}
