using System.Security.Claims;
using System.Text;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Cobranca.Api.Comum;

/// <summary>Nomes das informações gravadas no token.</summary>
public static class Claims
{
    public const string Usuario = "sub";
    public const string Loja = "loja";
    public const string Perfil = "perfil";
    public const string Nome = "nome";
}

public static class Politicas
{
    /// <summary>Só o dono da loja (catálogo, estoque, equipe).</summary>
    public const string Dono = "Dono";
}

public class OpcoesJwt
{
    /// <summary>Chave de assinatura, no mínimo 32 caracteres. Vem de Jwt__Chave no .env.</summary>
    public string Chave { get; set; } = "";
    public string Emissor { get; set; } = "cobranca-api";
    public int HorasDeValidade { get; set; } = 12;

    public SymmetricSecurityKey ChaveDeAssinatura() => new(Encoding.UTF8.GetBytes(Chave));
}

/// <summary>Quem fez a requisição, lido do token.</summary>
public class UsuarioLogado(IHttpContextAccessor http)
{
    private ClaimsPrincipal Principal => http.HttpContext?.User ?? new ClaimsPrincipal();

    private Guid Ler(string claim) => Guid.TryParse(Principal.FindFirstValue(claim), out var id) ? id : Guid.Empty;

    public Guid Id => Ler(Claims.Usuario);
    public Guid LojaId => Ler(Claims.Loja);
    public PerfilUsuario Perfil => Enum.TryParse<PerfilUsuario>(Principal.FindFirstValue(Claims.Perfil), out var p) ? p : PerfilUsuario.Vendedor;
    public bool EhDono => Perfil == PerfilUsuario.Dono;
    public bool EhVendedor => !EhDono;
}

/// <summary>RN-02: a loja de toda consulta vem do token (antes vinha do header X-Loja-Id).</summary>
public class LojaDoToken(UsuarioLogado usuario) : ILojaAtual
{
    public Guid LojaId => usuario.LojaId;
}

/// <summary>RN-06: senha guardada só como hash (PBKDF2 do ASP.NET Core Identity).</summary>
public static class Senhas
{
    private static readonly PasswordHasher<object> Hasher = new();
    private static readonly object Ninguem = new();

    public const int TamanhoMinimo = 8;

    public static string GerarHash(string senha) => Hasher.HashPassword(Ninguem, senha);

    public static bool Confere(string hash, string senha)
    {
        try { return Hasher.VerifyHashedPassword(Ninguem, hash, senha) != PasswordVerificationResult.Failed; }
        catch (FormatException) { return false; } // hash inválido (ex.: dado antigo de teste)
    }
}

public class EmissorDeToken(OpcoesJwt opcoes, TimeProvider relogio)
{
    public (string token, DateTime expiraEm) Emitir(Usuario u)
    {
        var expiraEm = relogio.GetUtcNow().UtcDateTime.AddHours(opcoes.HorasDeValidade);
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = opcoes.Emissor,
            Audience = opcoes.Emissor,
            Expires = expiraEm,
            Claims = new Dictionary<string, object>
            {
                [Claims.Usuario] = u.Id.ToString(),
                [Claims.Loja] = u.LojaId.ToString(),
                [Claims.Perfil] = u.Perfil.ToString(),
                [Claims.Nome] = u.Nome,
            },
            SigningCredentials = new SigningCredentials(opcoes.ChaveDeAssinatura(), SecurityAlgorithms.HmacSha256),
        });
        return (token, expiraEm);
    }
}
