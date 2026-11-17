using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>RN-25</summary>
public class Pagamento : EntidadeDaLoja
{
    public Guid ParcelaId { get; private set; }
    public decimal Valor { get; private set; }
    public DateTime RecebidoEm { get; private set; }
    public Guid RecebidoPorId { get; private set; }
    public string? FotoNotinhaUrl { get; private set; }

    private Pagamento() { }

    internal Pagamento(Guid id, Parcela parcela, decimal valor, DateTime recebidoEm, Guid recebidoPorId, string? fotoNotinhaUrl)
    {
        Id = id;
        LojaId = parcela.LojaId;
        ParcelaId = parcela.Id;
        Valor = valor;
        RecebidoEm = recebidoEm;
        RecebidoPorId = recebidoPorId;
        FotoNotinhaUrl = fotoNotinhaUrl;
    }
}
