using System.Security.Cryptography;
using System.Text;
using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>
/// Pedido de "esqueci a senha". O link enviado por e-mail leva um código aleatório; no banco fica só o hash dele,
/// para que quem ler o banco não consiga usar o link. Vale uma vez e por pouco tempo.
/// </summary>
public class RedefinicaoSenha
{
    public static readonly TimeSpan Validade = TimeSpan.FromHours(1);

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; }
    public string CodigoHash { get; private set; } = "";
    public DateTime CriadaEm { get; private set; }
    public DateTime ExpiraEm { get; private set; }
    public DateTime? UsadaEm { get; private set; }

    private RedefinicaoSenha() { }

    /// <summary>Cria o pedido e devolve o código em texto, que só vai no e-mail.</summary>
    public static (RedefinicaoSenha pedido, string codigo) Criar(Guid usuarioId, DateTime agora)
    {
        var codigo = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return (new RedefinicaoSenha { UsuarioId = usuarioId, CodigoHash = Hash(codigo), CriadaEm = agora, ExpiraEm = agora + Validade }, codigo);
    }

    public static string Hash(string codigo) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(codigo)));

    public bool Valida(DateTime agora) => UsadaEm is null && agora <= ExpiraEm;

    public void Usar(DateTime agora)
    {
        if (!Valida(agora)) throw new RegraDeNegocioException("RN-06", "Este link já foi usado ou expirou. Peça um novo.");
        UsadaEm = agora;
    }

    /// <summary>Um pedido novo cancela os anteriores que não foram usados.</summary>
    public void Invalidar(DateTime agora) => UsadaEm ??= agora;
}
