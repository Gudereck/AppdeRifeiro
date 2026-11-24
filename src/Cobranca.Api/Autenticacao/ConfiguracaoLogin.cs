using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace Cobranca.Api.Autenticacao;

/// <summary>
/// Configuração do login, lida das variáveis de ambiente (arquivo .env):
/// JWT_CHAVE assina os tokens; ADMIN_EMAIL e ADMIN_SENHA_HASH são a conta do administrador do sistema,
/// que não pertence a nenhuma loja e por isso não fica na tabela de usuários.
/// Para preencher tudo isso: dotnet run --project src/Cobranca.Api -- criar-admin
/// </summary>
public sealed class ConfiguracaoLogin
{
    public const string Emissor = "rotacred-api";
    public const string PerfilAdmin = "Admin";
    public static readonly TimeSpan Validade = TimeSpan.FromHours(12);

    public SymmetricSecurityKey Chave { get; }
    public string? AdminEmail { get; }
    public string? AdminSenhaHash { get; }
    public bool AdminConfigurado => AdminEmail is not null && AdminSenhaHash is not null;

    public ConfiguracaoLogin(IConfiguration config)
    {
        var chave = config["JWT_CHAVE"];
        if (string.IsNullOrWhiteSpace(chave) || Encoding.UTF8.GetByteCount(chave) < 32)
            throw new InvalidOperationException(
                "Falta a variável JWT_CHAVE (mínimo 32 caracteres). Rode: dotnet run --project src/Cobranca.Api -- criar-admin");
        Chave = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(chave));

        var email = config["ADMIN_EMAIL"]?.Trim().ToLowerInvariant();
        var hash = config["ADMIN_SENHA_HASH"]?.Trim();
        AdminEmail = string.IsNullOrEmpty(email) ? null : email;
        AdminSenhaHash = string.IsNullOrEmpty(hash) ? null : hash;
    }
}

/// <summary>RN-06: senha guardada só como hash (PBKDF2 do ASP.NET Identity, com sal e muitas iterações).</summary>
public static class Senhas
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Ninguem = new();
    // Hash de uma senha qualquer, usado para gastar o mesmo tempo quando o e-mail não existe.
    private static readonly string HashFalso = Hasher.HashPassword(Ninguem, Guid.NewGuid().ToString());

    public const int TamanhoMinimo = 8;

    public static string GerarHash(string senha) => Hasher.HashPassword(Ninguem, senha);

    /// <summary>
    /// Impressão digital do hash, gravada no token. Quando a senha muda, o hash muda,
    /// e os tokens emitidos com a senha antiga deixam de valer.
    /// </summary>
    public static string Versao(string hash) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(hash)))[..16];

    public static bool Confere(string? hash, string senha)
    {
        var resultado = Hasher.VerifyHashedPassword(Ninguem, hash ?? HashFalso, senha);
        return hash is not null && resultado != PasswordVerificationResult.Failed;
    }
}
