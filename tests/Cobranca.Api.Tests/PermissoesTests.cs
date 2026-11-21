using System.Net;
using Cobranca.Api.Tests.Infra;

namespace Cobranca.Api.Tests;

/// <summary>Quem pode o quê, e sessões que caem na hora (RN-02, RN-05, RN-06, RN-07, RN-16).</summary>
[Collection(ColecaoApi.Nome)]
public class PermissoesTests(ApiDeTeste api)
{
    [FatoComBanco]
    public async Task Sem_login_nada_abre_alem_da_saude_e_do_login()
    {
        var anonimo = api.Anonimo();
        (await anonimo.Get("/saude")).Esperar(HttpStatusCode.OK);
        foreach (var rota in new[] { "/loja", "/clientes", "/produtos", "/vendas", "/parcelas", "/painel", "/admin/lojas", "/usuarios/eu" })
            (await anonimo.Get(rota)).Esperar(HttpStatusCode.Unauthorized);
    }

    [FatoComBanco]
    public async Task Rotas_de_admin_so_para_o_admin_e_rotas_de_loja_so_para_a_loja()
    {
        var loja = await LojaDeTeste.Criar(api);
        (await loja.Dono.Get("/admin/lojas")).Esperar(HttpStatusCode.Forbidden);
        (await loja.VendedorA.Get("/admin/lojas")).Esperar(HttpStatusCode.Forbidden);
        var admin = await api.Admin();
        (await admin.Get("/admin/lojas")).Esperar(HttpStatusCode.OK);
        (await admin.Get("/clientes")).Esperar(HttpStatusCode.Forbidden); // o admin não é de nenhuma loja
    }

    [FatoComBanco]
    public async Task Vendedor_nao_faz_o_que_e_do_dono()
    {
        var loja = await LojaDeTeste.Criar(api);
        var produto = await loja.Produto();
        (await loja.VendedorA.Get("/usuarios")).Esperar(HttpStatusCode.Forbidden);
        (await loja.VendedorA.Post("/usuarios", new { nome = "X", email = "x@x.com", senha = "12345678", perfil = "Dono" })).Esperar(HttpStatusCode.Forbidden);
        (await loja.VendedorA.Put($"/produtos/{produto}", new { nome = "Mais barato", preco = 1m })).Esperar(HttpStatusCode.Forbidden);
        (await loja.VendedorA.Put("/loja/configuracoes", new { minutosPorVisita = 1 })).Esperar(HttpStatusCode.Forbidden);
        (await loja.VendedorA.Post("/estoque/entradas", new { produtoId = produto, quantidade = 1000 })).Esperar(HttpStatusCode.Forbidden);
    }

    [FatoComBanco]
    public async Task Uma_loja_nao_enxerga_nada_da_outra()
    {
        var a = await LojaDeTeste.Criar(api);
        var b = await LojaDeTeste.Criar(api);
        var cliente = await a.Cliente();
        var produto = await a.Produto();
        var venda = await a.VendaCrediario(cliente, produto);

        (await b.Dono.Get($"/clientes/{cliente}")).Esperar(HttpStatusCode.NotFound);
        (await b.Dono.Get($"/produtos/{produto}")).Esperar(HttpStatusCode.NotFound);
        (await b.Dono.Get($"/vendas/{venda["id"].Gid()}")).Esperar(HttpStatusCode.NotFound);
        var parcela = venda["parcelas"]![0]!["id"].Gid();
        (await b.Dono.Post($"/parcelas/{parcela}/pagamentos", new { valor = 10m, forma = "Dinheiro" })).Esperar(HttpStatusCode.NotFound);
        Assert.Empty((await b.Dono.Get("/clientes")).Json!.AsArray());
    }

    [FatoComBanco]
    public async Task Vendedor_so_ve_e_cobra_os_proprios_clientes()
    {
        var loja = await LojaDeTeste.Criar(api);
        var cliente = await loja.Cliente();
        var venda = await loja.VendaCrediario(cliente, await loja.Produto());
        var parcela = venda["parcelas"]![0]!["id"].Gid();

        (await loja.VendedorB.Get($"/clientes/{cliente}")).Esperar(HttpStatusCode.NotFound);
        Assert.Empty((await loja.VendedorB.Get("/clientes")).Json!.AsArray());
        Assert.Empty((await loja.VendedorB.Get("/parcelas")).Json!.AsArray());
        (await loja.VendedorB.Post($"/parcelas/{parcela}/pagamentos", new { valor = 10m, forma = "Dinheiro" })).Esperar(HttpStatusCode.NotFound);
        (await loja.Dono.Get($"/clientes/{cliente}")).Esperar(HttpStatusCode.OK); // o dono vê todos

        // Transferido para o B, o cliente muda de carteira.
        (await loja.VendedorA.Post($"/clientes/{cliente}/transferir", new { vendedorId = loja.VendedorBId })).Esperar(HttpStatusCode.Forbidden);
        (await loja.Dono.Post($"/clientes/{cliente}/transferir", new { vendedorId = loja.VendedorBId })).Esperar(HttpStatusCode.OK);
        (await loja.VendedorB.Get($"/clientes/{cliente}")).Esperar(HttpStatusCode.OK);
        (await loja.VendedorA.Get($"/clientes/{cliente}")).Esperar(HttpStatusCode.NotFound);
    }

    [FatoComBanco]
    public async Task Desativar_derruba_a_sessao_na_hora_e_reativar_volta()
    {
        var loja = await LojaDeTeste.Criar(api);
        (await loja.VendedorA.Get("/usuarios/eu")).Esperar(HttpStatusCode.OK);
        (await loja.Dono.Post($"/usuarios/{loja.VendedorAId}/desativar")).Esperar(HttpStatusCode.OK);
        (await loja.VendedorA.Get("/usuarios/eu")).Esperar(HttpStatusCode.Unauthorized);
        var login = await api.Anonimo().Post("/auth/login", new { email = loja.EmailVendedorA, senha = LojaDeTeste.SenhaPadrao });
        login.Esperar(HttpStatusCode.Forbidden);

        (await loja.Dono.Post($"/usuarios/{loja.VendedorAId}/reativar")).Esperar(HttpStatusCode.OK);
        await api.Entrar(loja.EmailVendedorA, LojaDeTeste.SenhaPadrao);
    }

    [FatoComBanco]
    public async Task Trocar_a_senha_derruba_as_outras_sessoes()
    {
        var loja = await LojaDeTeste.Criar(api);
        var outroAparelho = await api.Entrar(loja.EmailVendedorA, LojaDeTeste.SenhaPadrao);

        (await loja.VendedorA.Post("/conta/senha", new { senhaAtual = "errada", novaSenha = "nova-senha-456" })).Esperar(HttpStatusCode.UnprocessableEntity);
        (await loja.VendedorA.Post("/conta/senha", new { senhaAtual = LojaDeTeste.SenhaPadrao, novaSenha = "curta" })).Esperar(HttpStatusCode.UnprocessableEntity);
        var troca = (await loja.VendedorA.Post("/conta/senha", new { senhaAtual = LojaDeTeste.SenhaPadrao, novaSenha = "nova-senha-456" }))
            .Esperar(HttpStatusCode.OK);

        (await outroAparelho.Get("/usuarios/eu")).Esperar(HttpStatusCode.Unauthorized);
        (await loja.VendedorA.Get("/usuarios/eu")).Esperar(HttpStatusCode.Unauthorized); // token antigo
        loja.VendedorA.Token = troca.Json!["token"].Txt();
        (await loja.VendedorA.Get("/usuarios/eu")).Esperar(HttpStatusCode.OK);    // token novo
        await api.Entrar(loja.EmailVendedorA, "nova-senha-456");
    }

    [FatoComBanco]
    public async Task Loja_cancelada_perde_o_acesso_na_hora()
    {
        var loja = await LojaDeTeste.Criar(api);
        (await loja.Dono.Get("/loja")).Esperar(HttpStatusCode.OK);
        (await (await api.Admin()).Post($"/admin/lojas/{loja.LojaId}/cancelar")).Esperar(HttpStatusCode.OK);
        (await loja.Dono.Get("/loja")).Esperar(HttpStatusCode.Unauthorized);
        (await loja.VendedorA.Get("/clientes")).Esperar(HttpStatusCode.Unauthorized);
    }

    [FatoComBanco]
    public async Task Email_da_equipe_e_unico_no_sistema_e_senha_tem_tamanho_minimo()
    {
        var loja = await LojaDeTeste.Criar(api);
        (await loja.Dono.Post("/usuarios", new { nome = "Outro", email = loja.EmailVendedorA, senha = "12345678", perfil = "Vendedor" }))
            .Esperar(HttpStatusCode.Conflict);
        (await loja.Dono.Post("/usuarios", new { nome = "Outro", email = ApiDeTeste.AdminEmail, senha = "12345678", perfil = "Vendedor" }))
            .Esperar(HttpStatusCode.Conflict);
        (await loja.Dono.Post("/usuarios", new { nome = "Outro", email = "novo@teste.com", senha = "123", perfil = "Vendedor" }))
            .Esperar(HttpStatusCode.UnprocessableEntity);
        (await loja.Dono.Post($"/usuarios/{Guid.NewGuid()}/desativar")).Esperar(HttpStatusCode.NotFound);
    }
}
