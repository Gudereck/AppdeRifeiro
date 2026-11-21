namespace Cobranca.Api.Comum;

/// <summary>Nomes dos limites de tentativas (configurados no Program.cs).</summary>
public static class Limites
{
    public const string Login = "login";
    public const string Conta = "conta";

    public static string Ip(HttpContext http) => http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido";
}
