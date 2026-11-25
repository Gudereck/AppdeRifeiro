using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cobranca.Domain;

namespace Cobranca.Api.Tests;

[Collection("api")]
public class LoginTests(ApiFixture api)
{
    [FactComBanco]
    public async Task Senha_errada_e_sem_token_dao_401()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var http = api.Fabrica.CreateClient();

        var login = await http.PostAsJsonAsync("/auth/login", new { email = loja.EmailVendedor, senha = "errada" });
        var semToken = await http.GetAsync("/produtos");

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, semToken.StatusCode);
    }

    [FactComBanco]
    public async Task Loja_cancelada_nao_faz_login()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao, SituacaoAssinatura.Cancelada);

        var resposta = await api.Fabrica.CreateClient().PostAsJsonAsync("/auth/login", new { email = loja.EmailVendedor, senha = LojaDeTeste.Senha });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal("RN-05", (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("regra").GetString());
    }

    [FactComBanco]
    public async Task Vendedor_desativado_nao_faz_login()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var dono = await api.LogarAsync(loja.EmailDono);
        (await dono.PostAsync($"/usuarios/{loja.VendedorId}/desativar", null)).EnsureSuccessStatusCode();

        var resposta = await api.Fabrica.CreateClient().PostAsJsonAsync("/auth/login", new { email = loja.EmailVendedor, senha = LojaDeTeste.Senha });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal("RN-07", (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("regra").GetString());
    }

    [FactComBanco]
    public async Task Token_de_uma_loja_nao_enxerga_dados_de_outra()
    {
        var lojaA = await LojaDeTeste.CriarAsync(api.Conexao);
        var lojaB = await LojaDeTeste.CriarAsync(api.Conexao);
        var donoA = await api.LogarAsync(lojaA.EmailDono);

        Assert.Equal(HttpStatusCode.NotFound, (await donoA.GetAsync($"/produtos/{lojaB.PanelaId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await donoA.GetAsync($"/clientes/{lojaB.ClienteId}")).StatusCode);
    }
}
