using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cobranca.Api.Autenticacao;

/// <summary>Configuração "Jwt" (no .env: Jwt__Chave).</summary>
public class OpcoesJwt
{
    public string Chave { get; set; } = "";
    public string Emissor { get; set; } = "rotacred";
    public int HorasDeValidade { get; set; } = 12; // um dia de trabalho

    public SymmetricSecurityKey ChaveDeAssinatura()
    {
        if (Encoding.UTF8.GetByteCount(Chave) < 32)
            throw new InvalidOperationException(
                "Falta a variável Jwt__Chave (mínimo 32 caracteres). Gere com: openssl rand -hex 32");
        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Chave));
    }

    public TokenValidationParameters ParametrosDeValidacao() => new()
    {
        ValidIssuer = Emissor,
        ValidAudience = Emissor,
        IssuerSigningKey = ChaveDeAssinatura(),
        NameClaimType = Claims.Nome,
        RoleClaimType = Claims.Perfil,
        ClockSkew = TimeSpan.FromMinutes(1),
    };
}

/// <summary>Nomes das informações gravadas no token.</summary>
public static class Claims
{
    public const string Id = "sub";
    public const string Nome = "nome";
    public const string Email = "email";
    public const string Perfil = "perfil";
    public const string LojaId = "loja_id";
}

/// <summary>Perfil "Admin" é o administrador do sistema; "Dono" e "Vendedor" são de uma loja.</summary>
public record UsuarioLogado(Guid Id, string Nome, string Email, string Perfil, Guid? LojaId, string? LojaNome);

public record RespostaLogin(string Token, DateTime ExpiraEm, UsuarioLogado Usuario);

public class GeradorDeToken(OpcoesJwt opcoes, TimeProvider relogio)
{
    private readonly SigningCredentials _credenciais =
        new(opcoes.ChaveDeAssinatura(), SecurityAlgorithms.HmacSha256);

    public RespostaLogin Gerar(UsuarioLogado u)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        var expira = agora.AddHours(opcoes.HorasDeValidade);

        var claims = new List<Claim>
        {
            new(Claims.Id, u.Id.ToString()),
            new(Claims.Nome, u.Nome),
            new(Claims.Email, u.Email),
            new(Claims.Perfil, u.Perfil),
        };
        if (u.LojaId is { } lojaId) claims.Add(new(Claims.LojaId, lojaId.ToString()));

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = opcoes.Emissor,
            Audience = opcoes.Emissor,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = agora,
            NotBefore = agora,
            Expires = expira,
            SigningCredentials = _credenciais,
        });
        return new RespostaLogin(token, expira, u);
    }
}
