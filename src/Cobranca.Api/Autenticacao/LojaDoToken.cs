using Cobranca.Infrastructure.Dados;

namespace Cobranca.Api.Autenticacao;

/// <summary>
/// RN-02: a loja vem do token do usuário logado. Sem token (ou administrador), é Guid.Empty
/// e o filtro global não encontra nenhum dado de loja.
/// </summary>
internal class LojaDoToken(IHttpContextAccessor http) : ILojaAtual
{
    public Guid LojaId =>
        Guid.TryParse(http.HttpContext?.User.FindFirst(Claims.LojaId)?.Value, out var id) ? id : Guid.Empty;
}
