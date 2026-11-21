using Cobranca.Domain.Comum;

namespace Cobranca.Api.Fotos;

/// <summary>
/// Endereço de foto recebido junto com um registro (produto, pagamento, despesa...).
/// Só vale o endereço que o POST /fotos/{tipo} devolveu: da própria loja e do tipo certo.
/// Assim ninguém grava no banco um link para fora (rastreamento) nem a foto de outra loja.
/// </summary>
public static class EnderecoFoto
{
    /// <summary>Devolve o endereço limpo (ou null se vazio). Endereço inválido é recusado com 422.</summary>
    public static string? Conferir(string? url, Guid lojaId, TipoFoto tipo)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var partes = url.Trim().Split('/');
        // "/fotos/{loja}/{tipo}/{arquivo}" → ["", "fotos", loja, tipo, arquivo]
        if (partes is not ["", "fotos", var loja, var pasta, var arquivo]
            || loja != lojaId.ToString() || pasta != TiposFoto.Pasta(tipo) || !FotosEmDisco.NomeValido().IsMatch(arquivo))
            throw new RegraDeNegocioException("RN-01", "Foto inválida: envie a foto antes, pelo /fotos, e use o endereço devolvido.");
        return url.Trim();
    }
}
