using Cobranca.Api.Autenticacao;
using Cobranca.Domain;

namespace Cobranca.Api.Comum;

/// <summary>
/// Quem está fazendo a requisição numa rota de loja (dono ou vendedor).
/// Vem da conferência do token (já validada no banco); entra nos endpoints como parâmetro.
/// </summary>
public sealed record Sessao(Guid UsuarioId, Guid LojaId, PerfilUsuario Perfil)
{
    public bool EhDono => Perfil == PerfilUsuario.Dono;
    public bool EhVendedor => Perfil == PerfilUsuario.Vendedor;

    /// <summary>RN-16: o vendedor só mexe nos próprios clientes; o dono, em todos.</summary>
    public bool PodeAtender(Guid vendedorDoCliente) => EhDono || vendedorDoCliente == UsuarioId;

    public static ValueTask<Sessao?> BindAsync(HttpContext http)
    {
        var u = VerificacaoDeSessao.Atual(http);
        if (u?.LojaId is not { } loja || !Guid.TryParse(u.Id, out var id) || !Enum.TryParse<PerfilUsuario>(u.Perfil, out var perfil))
            throw new InvalidOperationException("Rota de loja sem sessão de loja: falta RequireAuthorization(Politicas.Loja).");
        return ValueTask.FromResult<Sessao?>(new Sessao(id, loja, perfil));
    }
}
