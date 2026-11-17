using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>Seção 6: pagamentos e atraso.</summary>
public class Parcela : EntidadeDaLoja
{
    public Guid VendaId { get; private set; }
    public Venda Venda { get; private set; } = null!;
    public int Numero { get; private set; }
    public DateOnly Vencimento { get; private set; }
    public decimal Valor { get; private set; }

    /// <summary>RN-26</summary>
    public decimal ValorPago { get; private set; }

    private readonly List<Pagamento> _pagamentos = [];
    public IReadOnlyList<Pagamento> Pagamentos => _pagamentos;

    public decimal Saldo => Valor - ValorPago;

    /// <summary>RN-27</summary>
    public StatusParcela Status =>
        ValorPago == 0 ? StatusParcela.Aberta
        : Saldo > 0 ? StatusParcela.Parcial
        : StatusParcela.Paga;

    private Parcela() { }

    internal Parcela(Venda venda, int numero, DateOnly vencimento, decimal valor)
    {
        LojaId = venda.LojaId;
        VendaId = venda.Id;
        Venda = venda;
        Numero = numero;
        Vencimento = vencimento;
        Valor = valor;
    }

    /// <summary>RN-28: calculado, nunca gravado.</summary>
    public bool EstaAtrasada(DateOnly hoje) => Vencimento < hoje && Saldo > 0;

    public int DiasDeAtraso(DateOnly hoje) =>
        EstaAtrasada(hoje) ? hoje.DayNumber - Vencimento.DayNumber : 0;

    /// <summary>RN-25 e RN-26.</summary>
    public Pagamento RegistrarPagamento(Guid id, decimal valor, DateTime recebidoEm, Guid recebidoPorId, string? fotoNotinhaUrl = null)
    {
        if (valor <= 0)
            throw new RegraDeNegocioException("RN-25", "O valor do pagamento deve ser maior que zero.");
        // TODO (dúvida em aberto "Pagamento a mais"): hoje recusa; a suposição é abater a próxima parcela.
        if (valor > Saldo)
            throw new RegraDeNegocioException("RN-26", "O pagamento não pode passar do saldo da parcela.");

        var pagamento = new Pagamento(id, this, valor, recebidoEm, recebidoPorId, fotoNotinhaUrl);
        _pagamentos.Add(pagamento);
        ValorPago += valor;
        Venda.AtualizarStatus();
        return pagamento;
    }
}
