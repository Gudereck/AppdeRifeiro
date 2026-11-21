using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>RN-25. Um pagamento tem uma forma só; pagamento dividido vira vários registros.</summary>
public class Pagamento : EntidadeDaLoja
{
    public Guid ParcelaId { get; private set; }
    public decimal Valor { get; private set; }
    public FormaPagamento Forma { get; private set; }
    public DateTime RecebidoEm { get; private set; }
    public Guid RecebidoPorId { get; private set; }
    public string? FotoReciboUrl { get; private set; }

    private Pagamento() { }

    internal Pagamento(Guid id, Parcela parcela, decimal valor, FormaPagamento forma, DateTime recebidoEm, Guid recebidoPorId, string? fotoReciboUrl)
    {
        Id = id;
        LojaId = parcela.LojaId;
        ParcelaId = parcela.Id;
        Valor = valor;
        Forma = forma;
        RecebidoEm = recebidoEm;
        RecebidoPorId = recebidoPorId;
        FotoReciboUrl = fotoReciboUrl;
    }
}
