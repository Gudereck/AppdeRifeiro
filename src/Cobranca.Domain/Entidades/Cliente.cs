using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>
/// Endereço em partes (1ª forma normal): permite filtrar por bairro e montar a rota.
/// Gravado em colunas da própria tabela de clientes.
/// </summary>
public record Endereco(
    string Logradouro,
    string Numero,
    string Bairro,
    string Cidade,
    string UF,
    string? Complemento = null,
    string? Cep = null,
    string? Referencia = null)
{
    public override string ToString() =>
        $"{Logradouro}, {Numero}{(Complemento is null ? "" : $" — {Complemento}")} · {Bairro}";
}

/// <summary>Seção 4: cada cliente pertence a um único vendedor.</summary>
public class Cliente : EntidadeDaLoja
{
    public string Nome { get; private set; } = "";
    public string Telefone { get; private set; } = "";
    /// <summary>Opcional; quando informado, único na loja (evita cadastro repetido).</summary>
    public string? Cpf { get; private set; }
    public Endereco Endereco { get; private set; } = null!;

    /// <summary>RN-15: sem localização, o cliente fica fora da rota.</summary>
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }

    /// <summary>RN-16</summary>
    public Guid VendedorId { get; private set; }

    private Cliente() { }

    public Cliente(Guid id, Guid lojaId, Guid vendedorId, string nome, string telefone, Endereco endereco)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome) && !string.IsNullOrWhiteSpace(telefone), "RN-14",
            "Nome, telefone e endereço são obrigatórios.");
        Exigir(!string.IsNullOrWhiteSpace(endereco.Logradouro) && !string.IsNullOrWhiteSpace(endereco.Numero)
               && !string.IsNullOrWhiteSpace(endereco.Bairro), "RN-14", "Nome, telefone e endereço são obrigatórios.");

        Id = id;
        LojaId = lojaId;
        VendedorId = vendedorId;
        Nome = nome.Trim();
        Telefone = telefone.Trim();
        Endereco = endereco;
    }

    /// <summary>RN-14: nome e telefone continuam obrigatórios.</summary>
    public void AlterarContato(string nome, string telefone)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome) && !string.IsNullOrWhiteSpace(telefone), "RN-14",
            "Nome, telefone e endereço são obrigatórios.");
        Nome = nome.Trim();
        Telefone = telefone.Trim();
    }

    public bool TemLocalizacao => Latitude.HasValue && Longitude.HasValue;

    public void DefinirCpf(string? cpf)
    {
        var digitos = cpf is null ? "" : new string(cpf.Where(char.IsDigit).ToArray());
        Exigir(digitos.Length is 0 or 11, "RN-14", "O CPF tem 11 dígitos.");
        Cpf = digitos.Length == 0 ? null : digitos;
    }

    public void DefinirLocalizacao(double latitude, double longitude)
    {
        Latitude = latitude;
        Longitude = longitude;
    }

    public void AlterarEndereco(Endereco endereco)
    {
        Exigir(!string.IsNullOrWhiteSpace(endereco.Logradouro) && !string.IsNullOrWhiteSpace(endereco.Numero)
               && !string.IsNullOrWhiteSpace(endereco.Bairro), "RN-14", "Nome, telefone e endereço são obrigatórios.");
        Endereco = endereco;
        Latitude = Longitude = null; // o ponto antigo não vale para o endereço novo
    }

    /// <summary>Dúvida em aberto "Troca de vendedor": suposição é que só o dono faz.</summary>
    public void TransferirPara(Guid novoVendedorId) => VendedorId = novoVendedorId;
}
