namespace Cobranca.Api.Seguranca;

/// <summary>
/// Eventos de segurança, todos com o prefixo "SEGURANCA" para achar fácil nos logs:
///   docker compose ... logs api | grep SEGURANCA
/// ou com deploy/ver-seguranca.sh, que resume por tipo e por IP.
/// Nunca registra senha nem token.
/// </summary>
public static partial class LogSeguranca
{
    public const string Categoria = "Seguranca";

    [LoggerMessage(1001, LogLevel.Information, "SEGURANCA login_ok perfil={Perfil} email={Email} ip={Ip}")]
    public static partial void LoginOk(this ILogger log, string perfil, string email, string? ip);

    [LoggerMessage(1002, LogLevel.Warning, "SEGURANCA login_falhou email={Email} ip={Ip} falhas={Falhas}")]
    public static partial void LoginFalhou(this ILogger log, string email, string? ip, int falhas);

    [LoggerMessage(1003, LogLevel.Warning, "SEGURANCA login_bloqueado email={Email} ip={Ip} (muitas senhas erradas)")]
    public static partial void LoginBloqueado(this ILogger log, string email, string? ip);

    [LoggerMessage(1004, LogLevel.Warning, "SEGURANCA login_recusado motivo={Motivo} email={Email} ip={Ip}")]
    public static partial void LoginRecusado(this ILogger log, string motivo, string email, string? ip);

    [LoggerMessage(1005, LogLevel.Warning, "SEGURANCA token_invalido erro={Erro} caminho={Caminho} ip={Ip}")]
    public static partial void TokenInvalido(this ILogger log, string erro, string caminho, string? ip);

    [LoggerMessage(1006, LogLevel.Warning, "SEGURANCA sessao_revogada usuario={UsuarioId} caminho={Caminho} ip={Ip} (desativado, loja cancelada ou perfil mudou)")]
    public static partial void SessaoRevogada(this ILogger log, string? usuarioId, string caminho, string? ip);

    [LoggerMessage(1007, LogLevel.Warning, "SEGURANCA acesso_negado usuario={UsuarioId} perfil={Perfil} caminho={Caminho} ip={Ip}")]
    public static partial void AcessoNegado(this ILogger log, string? usuarioId, string? perfil, string caminho, string? ip);

    [LoggerMessage(1008, LogLevel.Warning, "SEGURANCA limite_excedido caminho={Caminho} ip={Ip}")]
    public static partial void LimiteExcedido(this ILogger log, string caminho, string? ip);

    [LoggerMessage(1009, LogLevel.Warning, "SEGURANCA configuracao {Problema}")]
    public static partial void Configuracao(this ILogger log, string problema);

    public static string? Ip(this HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString();
}
