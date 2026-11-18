using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>
/// Seção 7: rota de cobrança do vendedor num dia (RN-38). Uma por vendedor por dia.
/// Guarda o resultado do cálculo como foi gerado (ordem, horários, distância).
/// </summary>
public class Rota : EntidadeDaLoja
{
    public Guid VendedorId { get; private set; }
    public DateOnly Data { get; private set; }
    public DateTime GeradaEm { get; private set; }
    public decimal DistanciaKm { get; private set; }

    private readonly List<ParadaRota> _paradas = [];
    public IReadOnlyList<ParadaRota> Paradas => _paradas;

    private Rota() { }

    public Rota(Usuario vendedor, DateOnly data, DateTime geradaEm, decimal distanciaKm)
    {
        LojaId = vendedor.LojaId;
        VendedorId = vendedor.Id;
        Data = data;
        GeradaEm = geradaEm;
        DistanciaKm = decimal.Round(distanciaKm, 2, MidpointRounding.AwayFromZero); // 12,345 → 12,35
    }

    /// <summary>RN-34 e RN-39: cada cliente uma vez, com a ordem e a chegada prevista.</summary>
    public ParadaRota AdicionarParada(Cliente cliente, TimeOnly chegadaPrevista)
    {
        ExigirMesmaLoja(LojaId, cliente, "RN-02");
        Exigir(cliente.VendedorId == VendedorId, "RN-33", "O cliente é de outro vendedor.");
        Exigir(cliente.TemLocalizacao, "RN-15", "Cliente sem localização fica fora da rota.");
        Exigir(_paradas.All(p => p.ClienteId != cliente.Id), "RN-34", "O cliente já está na rota.");
        var parada = new ParadaRota(this, cliente.Id, _paradas.Count + 1, chegadaPrevista);
        _paradas.Add(parada);
        return parada;
    }
}

public class ParadaRota : EntidadeDaLoja
{
    public Guid RotaId { get; private set; }
    public Guid ClienteId { get; private set; }
    public int Ordem { get; private set; }
    public TimeOnly ChegadaPrevista { get; private set; }

    private ParadaRota() { }

    internal ParadaRota(Rota rota, Guid clienteId, int ordem, TimeOnly chegadaPrevista)
    {
        LojaId = rota.LojaId;
        RotaId = rota.Id;
        ClienteId = clienteId;
        Ordem = ordem;
        ChegadaPrevista = chegadaPrevista;
    }
}
