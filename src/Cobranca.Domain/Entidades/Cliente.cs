using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>Seção 4: cada cliente pertence a um único vendedor.</summary>
public class Cliente : EntidadeDaLoja
{
    public string Nome { get; private set; } = "";
    public string Telefone { get; private set; } = "";
    public string Endereco { get; private set; } = "";

    /// <summary>RN-15: sem localização, o cliente fica fora da rota.</summary>
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }

    /// <summary>RN-16</summary>
    public Guid VendedorId { get; private set; }

    private Cliente() { }

    public Cliente(Guid id, Guid lojaId, Guid vendedorId, string nome, string telefone, string endereco)
    {
        if (string.IsNullOrWhiteSpace(nome) || string.IsNullOrWhiteSpace(telefone) || string.IsNullOrWhiteSpace(endereco))
            throw new RegraDeNegocioException("RN-14", "Nome, telefone e endereço são obrigatórios.");

        Id = id;
        LojaId = lojaId;
        VendedorId = vendedorId;
        Nome = nome.Trim();
        Telefone = telefone.Trim();
        Endereco = endereco.Trim();
    }

    public bool TemLocalizacao => Latitude.HasValue && Longitude.HasValue;

    public void DefinirLocalizacao(double latitude, double longitude)
    {
        Latitude = latitude;
        Longitude = longitude;
    }
}
