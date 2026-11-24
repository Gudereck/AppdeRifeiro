using Cobranca.Api.Autenticacao;
using Cobranca.Api.Catalogo;
using Cobranca.Api.Clientes;
using Cobranca.Api.Cobranca;
using Cobranca.Api.Operacao;
using Cobranca.Api.Usuarios;
using Cobranca.Api.Vendas;

namespace Cobranca.Api.Lojas;

public static class RotasDaLoja
{
    /// <summary>
    /// Todas as rotas de uma loja. Exigem login de dono ou vendedor (com a loja no token);
    /// as que são só do dono acrescentam a política Dono. O administrador do sistema não entra aqui.
    /// </summary>
    public static void MapRotasDaLoja(this IEndpointRouteBuilder app)
    {
        var loja = app.MapGroup("").RequireAuthorization(Politicas.Loja);
        loja.MapLoja();
        loja.MapUsuarios();
        loja.MapClientes();
        loja.MapCatalogo();
        loja.MapEstoque();
        loja.MapVendas();
        loja.MapCobranca();
        loja.MapOperacao();
    }
}
