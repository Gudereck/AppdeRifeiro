using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Cobranca.Api.Comum;
using Cobranca.Api.Seguranca;
using Cobranca.Infrastructure.Dados;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Cobranca.Api.Autenticacao;

public record PedidoLogin(string? Email, string? Senha);
public record UsuarioLogado(string Id, string Nome, string Email, string Perfil, Guid? LojaId);
public record RespostaLogin(string Token, DateTime ExpiraEm, UsuarioLogado Usuario);

public static class LoginEndpoints
{
    public const string ClaimLoja = "loja";
    public const string ClaimPerfil = "perfil";
    /// <summary>Versão da senha (ver Senhas.Versao): trocar a senha derruba as sessões abertas.</summary>
    public const string ClaimVersaoSenha = "sv";
    public const string PoliticaLimite = "login";
    public const int TentativasPorMinuto = 10;
    private const string ErroGenerico = "E-mail ou senha incorretos.";
    private const int TamanhoMaximoEmail = 254;
    private const int TamanhoMaximoSenha = 128; // evita gastar CPU calculando hash de textos enormes

    public static void MapLogin(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/auth").WithTags("Login");

        grupo.MapPost("/login", Entrar).AllowAnonymous().RequireRateLimiting(PoliticaLimite);
        // A conferência no banco (ativo, loja, perfil) já foi feita ao validar o token.
        grupo.MapGet("/eu", (HttpContext http) =>
            VerificacaoDeSessao.Atual(http) is { } u ? Results.Ok(u) : Results.Unauthorized());
    }

    /// <summary>RN-05, RN-06 e RN-07.</summary>
    private static async Task<Results<Ok<RespostaLogin>, ProblemHttpResult>> Entrar(
        PedidoLogin pedido, HttpContext http, ConfiguracaoLogin config, CobrancaDbContext db,
        BloqueioDeLogin bloqueio, TimeProvider relogio, ILoggerFactory logs, CancellationToken ct)
    {
        var log = logs.CreateLogger(LogSeguranca.Categoria);
        var ip = http.Ip();
        var email = (pedido.Email ?? "").Trim().ToLowerInvariant();
        var senha = pedido.Senha ?? "";
        if (email.Length == 0 || senha.Length == 0)
            return Erro(StatusCodes.Status400BadRequest, "Preencha o e-mail e a senha.");
        // Validação no servidor: nada de confiar no formulário do navegador.
        if (email.Length > TamanhoMaximoEmail || !email.Contains('@') || senha.Length > TamanhoMaximoSenha)
            return Erro(StatusCodes.Status401Unauthorized, ErroGenerico);

        if (bloqueio.EstaBloqueado(email))
        {
            log.LoginBloqueado(email, ip);
            return Erro(StatusCodes.Status429TooManyRequests,
                $"Muitas senhas erradas para este e-mail. Tente de novo em {BloqueioDeLogin.Janela.TotalMinutes:0} minutos.");
        }

        ProblemHttpResult SenhaErrada()
        {
            log.LoginFalhou(email, ip, bloqueio.RegistrarFalha(email));
            return Erro(StatusCodes.Status401Unauthorized, ErroGenerico);
        }

        // Administrador do sistema: vem do .env, não do banco.
        if (config.AdminConfigurado && email == config.AdminEmail)
        {
            if (!Senhas.Confere(config.AdminSenhaHash, senha)) return SenhaErrada();
            bloqueio.Limpar(email);
            log.LoginOk(ConfiguracaoLogin.PerfilAdmin, email, ip);
            return TypedResults.Ok(Emitir(config, relogio, new UsuarioLogado("admin", "Administrador", email, ConfiguracaoLogin.PerfilAdmin, null),
                Senhas.Versao(config.AdminSenhaHash!)));
        }

        // Dono ou vendedor: o e-mail é único no sistema todo, então a busca ignora o filtro por loja.
        // Senhas.Confere com hash nulo gasta o mesmo tempo, para não revelar quais e-mails existem.
        var usuario = await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email, ct);
        if (!Senhas.Confere(usuario?.SenhaHash, senha) || usuario is null) return SenhaErrada();

        // As mensagens abaixo só aparecem para quem acertou a senha.
        if (!usuario.Ativo) // RN-07
        {
            log.LoginRecusado("usuario_desativado", email, ip);
            return Erro(StatusCodes.Status403Forbidden, "Seu acesso foi desativado. Fale com o dono da loja.");
        }

        if (!SituacaoDaLoja.PermiteLogin(await SituacaoDaLoja.Calcular(db, usuario.LojaId, relogio.Hoje(), ct))) // RN-05
        {
            log.LoginRecusado("loja_cancelada", email, ip);
            return Erro(StatusCodes.Status403Forbidden, "O plano desta loja foi cancelado. Fale com o suporte do RotaCred.");
        }

        bloqueio.Limpar(email);
        log.LoginOk(usuario.Perfil.ToString(), email, ip);
        return TypedResults.Ok(Emitir(config, relogio,
            new UsuarioLogado(usuario.Id.ToString(), usuario.Nome, usuario.Email, usuario.Perfil.ToString(), usuario.LojaId),
            Senhas.Versao(usuario.SenhaHash)));
    }

    internal static RespostaLogin Emitir(ConfiguracaoLogin config, TimeProvider relogio, UsuarioLogado u, string versaoSenha)
    {
        var expira = relogio.GetUtcNow().UtcDateTime.Add(ConfiguracaoLogin.Validade);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, u.Id),
            new(JwtRegisteredClaimNames.Email, u.Email),
            new(JwtRegisteredClaimNames.Name, u.Nome),
            new(ClaimPerfil, u.Perfil),
            new(ClaimVersaoSenha, versaoSenha),
        };
        if (u.LojaId is { } loja) claims.Add(new Claim(ClaimLoja, loja.ToString()));

        var token = new JwtSecurityToken(
            issuer: ConfiguracaoLogin.Emissor,
            audience: ConfiguracaoLogin.Emissor,
            claims: claims,
            expires: expira,
            signingCredentials: new SigningCredentials(config.Chave, SecurityAlgorithms.HmacSha256));
        return new RespostaLogin(new JwtSecurityTokenHandler().WriteToken(token), expira, u);
    }

    private static ProblemHttpResult Erro(int status, string mensagem) => TypedResults.Problem(detail: mensagem, statusCode: status);
}
