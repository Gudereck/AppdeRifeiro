namespace Cobranca.Api.Autenticacao;

/// <summary>
/// Quem pode o quê. Toda rota exige login por padrão (política padrão no Program.cs);
/// só /saude e /auth/login são abertas, e cada uma diz isso explicitamente.
/// </summary>
public static class Politicas
{
    /// <summary>Administrador do sistema (não pertence a nenhuma loja).</summary>
    public const string Admin = "Admin";

    /// <summary>Dono de uma loja.</summary>
    public const string Dono = "Dono";

    /// <summary>Qualquer pessoa de uma loja (dono ou vendedor), sempre com a loja no token.</summary>
    public const string Loja = "Loja";
}
