using Microsoft.AspNetCore.Identity;

namespace Cobranca.Api.Autenticacao;

/// <summary>
/// RN-06: só o hash da senha vai para o banco (PBKDF2 com sal, o mesmo do ASP.NET Identity).
/// </summary>
public static class Senhas
{
    public const int TamanhoMinimo = 6;

    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Ninguem = new();

    public static string Hash(string senha) => Hasher.HashPassword(Ninguem, senha);

    public static bool Confere(string hash, string senha) =>
        Hasher.VerifyHashedPassword(Ninguem, hash, senha) != PasswordVerificationResult.Failed;
}
