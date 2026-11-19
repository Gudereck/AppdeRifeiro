using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace Cobranca.Api.Autenticacao;

public record PedidoLogin(string Email, string Senha);
public record UsuarioLogado(string Id, string Nome, string Email, string Perfil, Guid? LojaId);
public record RespostaLogin(string Token, DateTime ExpiraEm, UsuarioLogado Usuario);

public static class LoginEndpoints
{
    public const string ClaimLoja = "loja";
    public const string ClaimPerfil = "perfil";
    public const string PoliticaLimite = "login";
    private const string ErroGenerico = "E-mail ou senha incorretos.";

    public static void MapLogin(this IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/auth").WithTags("Login");

        grupo.MapPost("/login", Entrar).RequireRateLimiting(PoliticaLimite);
        grupo.MapGet("/eu", (ClaimsPrincipal u) => Results.Ok(DoToken(u))).RequireAuthorization();
    }

    private static async Task<Results<Ok<RespostaLogin>, ProblemHttpResult>> Entrar(
        PedidoLogin pedido, ConfiguracaoLogin config, CobrancaDbContext db, CancellationToken ct)
    {
        var email = (pedido.Email ?? "").Trim().ToLowerInvariant();
        var senha = pedido.Senha ?? "";
        if (email.Length == 0 || senha.Length == 0)
            return Erro(StatusCodes.Status400BadRequest, "Preencha o e-mail e a senha.");

        // Administrador do sistema: vem do .env, não do banco.
        if (config.AdminConfigurado && email == config.AdminEmail)
        {
            if (!Senhas.Confere(config.AdminSenhaHash, senha)) return Erro(StatusCodes.Status401Unauthorized, ErroGenerico);
            return TypedResults.Ok(Emitir(config, new UsuarioLogado("admin", "Administrador", email, ConfiguracaoLogin.PerfilAdmin, null)));
        }

        // Dono ou vendedor: o e-mail é único no sistema todo, então a busca ignora o filtro por loja.
        var usuario = await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email, ct);
        if (!Senhas.Confere(usuario?.SenhaHash, senha) || usuario is null)
            return Erro(StatusCodes.Status401Unauthorized, ErroGenerico);

        // RN-07: desativado não entra.
        if (!usuario.Ativo)
            return Erro(StatusCodes.Status403Forbidden, "Seu acesso foi desativado. Fale com o dono da loja.");

        // RN-05: loja com o plano cancelado não entra.
        var assinatura = await db.Assinaturas.AsNoTracking().Include(a => a.Mensalidades)
            .Where(a => a.LojaId == usuario.LojaId).OrderByDescending(a => a.Inicio).FirstOrDefaultAsync(ct);
        if (assinatura is not null && !Assinatura.PermiteLogin(assinatura.Situacao(DateOnly.FromDateTime(DateTime.Now))))
            return Erro(StatusCodes.Status403Forbidden, "O plano desta loja foi cancelado. Fale com o suporte do RotaCred.");

        return TypedResults.Ok(Emitir(config,
            new UsuarioLogado(usuario.Id.ToString(), usuario.Nome, usuario.Email, usuario.Perfil.ToString(), usuario.LojaId)));
    }

    private static RespostaLogin Emitir(ConfiguracaoLogin config, UsuarioLogado u)
    {
        var expira = DateTime.UtcNow.Add(ConfiguracaoLogin.Validade);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, u.Id),
            new(JwtRegisteredClaimNames.Email, u.Email),
            new(JwtRegisteredClaimNames.Name, u.Nome),
            new(ClaimPerfil, u.Perfil),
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

    private static UsuarioLogado DoToken(ClaimsPrincipal u) => new(
        u.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? "",
        u.FindFirstValue(JwtRegisteredClaimNames.Name) ?? "",
        u.FindFirstValue(JwtRegisteredClaimNames.Email) ?? "",
        u.FindFirstValue(ClaimPerfil) ?? "",
        Guid.TryParse(u.FindFirstValue(ClaimLoja), out var loja) ? loja : null);

    private static ProblemHttpResult Erro(int status, string mensagem) => TypedResults.Problem(detail: mensagem, statusCode: status);
}
