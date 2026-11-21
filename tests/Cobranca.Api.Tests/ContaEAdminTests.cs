using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cobranca.Api.Comum;
using Cobranca.Api.Endpoints;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;

namespace Cobranca.Api.Tests;

[Collection("api")]
public class ContaTests(ApiFixture api)
{
    private async Task<HttpStatusCode> Login(string email, string senha) =>
        (await api.Fabrica.CreateClient().PostAsJsonAsync("/auth/login", new { email, senha })).StatusCode;

    [FactComBanco]
    public async Task Esqueci_a_senha_manda_link_que_cria_senha_nova_e_so_vale_uma_vez()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var http = api.Fabrica.CreateClient();

        var pedido = await http.PostAsJsonAsync("/auth/esqueci-senha", new { email = loja.EmailVendedor.ToUpperInvariant() });

        Assert.Equal(HttpStatusCode.OK, pedido.StatusCode);
        var email = api.Emails.UltimoPara(loja.EmailVendedor);
        Assert.NotNull(email);
        var codigo = Regex.Match(email.Texto, @"https://app\.teste/\?redefinir=([A-Za-z0-9_-]+)").Groups[1].Value;
        Assert.NotEmpty(codigo);

        var redefinir = await http.PostAsJsonAsync("/auth/redefinir-senha", new { codigo, novaSenha = "senha-nova-123" });
        var deNovo = await http.PostAsJsonAsync("/auth/redefinir-senha", new { codigo, novaSenha = "outra-senha-456" });

        Assert.Equal(HttpStatusCode.OK, redefinir.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, deNovo.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await Login(loja.EmailVendedor, "senha-nova-123"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Login(loja.EmailVendedor, LojaDeTeste.Senha));
    }

    [FactComBanco]
    public async Task Esqueci_a_senha_com_email_desconhecido_responde_igual_e_nao_envia_nada()
    {
        var http = api.Fabrica.CreateClient();
        var conhecido = await LojaDeTeste.CriarAsync(api.Conexao);

        var r1 = await http.PostAsJsonAsync("/auth/esqueci-senha", new { email = "ninguem@nao-existe.com" });
        var r2 = await http.PostAsJsonAsync("/auth/esqueci-senha", new { email = conhecido.EmailDono });

        Assert.Equal(HttpStatusCode.OK, r1.StatusCode);
        Assert.Equal(await r2.Content.ReadAsStringAsync(), await r1.Content.ReadAsStringAsync());
        Assert.Null(api.Emails.UltimoPara("ninguem@nao-existe.com"));
    }

    [FactComBanco]
    public async Task Pedido_novo_cancela_o_link_anterior()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var http = api.Fabrica.CreateClient();
        string Codigo() => Regex.Match(api.Emails.UltimoPara(loja.EmailDono)!.Texto, @"redefinir=([A-Za-z0-9_-]+)").Groups[1].Value;

        await http.PostAsJsonAsync("/auth/esqueci-senha", new { email = loja.EmailDono });
        var primeiro = Codigo();
        await http.PostAsJsonAsync("/auth/esqueci-senha", new { email = loja.EmailDono });

        var antigo = await http.PostAsJsonAsync("/auth/redefinir-senha", new { codigo = primeiro, novaSenha = "senha-nova-123" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, antigo.StatusCode);
    }

    [FactComBanco]
    public async Task Trocar_a_propria_senha_pede_a_atual()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var errada = await vendedor.PostAsJsonAsync("/eu/senha", new { senhaAtual = "nao-e-essa", novaSenha = "senha-nova-123" });
        var curta = await vendedor.PostAsJsonAsync("/eu/senha", new { senhaAtual = LojaDeTeste.Senha, novaSenha = "123" });
        var certa = await vendedor.PostAsJsonAsync("/eu/senha", new { senhaAtual = LojaDeTeste.Senha, novaSenha = "senha-nova-123" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, errada.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, curta.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, certa.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await Login(loja.EmailVendedor, "senha-nova-123"));
    }

    [FactComBanco]
    public async Task Dono_define_senha_nova_do_vendedor_e_vendedor_nao_mexe_na_dos_outros()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var dono = await api.LogarAsync(loja.EmailDono);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var peloDono = await dono.PostAsJsonAsync($"/usuarios/{loja.VendedorId}/senha", new { novaSenha = "definida-pelo-dono" });
        var peloVendedor = await vendedor.PostAsJsonAsync($"/usuarios/{loja.VendedorId}/senha", new { novaSenha = "tentativa-123" });

        Assert.Equal(HttpStatusCode.OK, peloDono.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, peloVendedor.StatusCode);
        Assert.Equal(HttpStatusCode.OK, await Login(loja.EmailVendedor, "definida-pelo-dono"));
    }
}

[Collection("api")]
public class AdminTests(ApiFixture api)
{
    private async Task<HttpClient> AdminAsync()
    {
        var email = $"admin-{Guid.NewGuid():N}@teste.com"[..30];
        await using (var db = Banco.Contexto(api.Conexao))
        {
            db.Administradores.Add(new Administrador("Admin", email, Senhas.GerarHash(LojaDeTeste.Senha)));
            await db.SaveChangesAsync();
        }
        return await api.LogarAsync(email);
    }

    private static async Task<AdminLojaResposta> Loja(HttpClient admin, Guid id) =>
        (await admin.GetFromJsonAsync<List<AdminLojaResposta>>("/admin/lojas", ApiFixture.Json))!.Single(l => l.Id == id);

    [FactComBanco]
    public async Task Admin_registra_pagamento_e_a_loja_atrasada_volta_a_vender()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao, SituacaoAssinatura.Atrasada);
        var admin = await AdminAsync();
        var vendedor = await api.LogarAsync(loja.EmailVendedor);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await vendedor.PostAsJsonAsync("/vendas", loja.NovaVenda())).StatusCode); // RN-04

        var antes = await Loja(admin, loja.LojaId);
        Assert.Equal(SituacaoAssinatura.Atrasada, antes.Situacao);
        Assert.True(antes.MensalidadesEmAtraso > 0);

        var mensalidades = await admin.GetFromJsonAsync<List<MensalidadeResposta>>($"/admin/lojas/{loja.LojaId}/mensalidades", ApiFixture.Json);
        foreach (var m in mensalidades!.Where(m => m.PagaEm is null))
            (await admin.PostAsJsonAsync($"/admin/mensalidades/{m.Id}/pagamento", new { })).EnsureSuccessStatusCode();

        var depois = await Loja(admin, loja.LojaId);
        Assert.Equal(SituacaoAssinatura.Ativa, depois.Situacao);
        Assert.Equal(0, depois.MensalidadesEmAtraso);
        Assert.Equal(HttpStatusCode.Created, (await vendedor.PostAsJsonAsync("/vendas", loja.NovaVenda())).StatusCode);
    }

    [FactComBanco]
    public async Task Pagar_duas_vezes_e_recusado_e_desfazer_volta_a_ficar_em_aberto()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao, SituacaoAssinatura.Atrasada);
        var admin = await AdminAsync();
        var m = (await Loja(admin, loja.LojaId)).ProximaMensalidade!;

        (await admin.PostAsJsonAsync($"/admin/mensalidades/{m.Id}/pagamento", new { })).EnsureSuccessStatusCode();
        var deNovo = await admin.PostAsJsonAsync($"/admin/mensalidades/{m.Id}/pagamento", new { });
        var desfeito = await admin.DeleteAsync($"/admin/mensalidades/{m.Id}/pagamento");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, deNovo.StatusCode);
        Assert.Equal(HttpStatusCode.OK, desfeito.StatusCode);
        Assert.Equal(m.Id, (await Loja(admin, loja.LojaId)).ProximaMensalidade!.Id);
    }

    [FactComBanco]
    public async Task Cancelar_bloqueia_o_login_e_reativar_libera()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var admin = await AdminAsync();
        async Task<HttpStatusCode> Entrar() =>
            (await api.Fabrica.CreateClient().PostAsJsonAsync("/auth/login", new { email = loja.EmailVendedor, senha = LojaDeTeste.Senha })).StatusCode;

        (await admin.PostAsync($"/admin/lojas/{loja.LojaId}/cancelar", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.UnprocessableEntity, await Entrar()); // RN-05

        (await admin.PostAsync($"/admin/lojas/{loja.LojaId}/reativar", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, await Entrar());
    }

    [FactComBanco]
    public async Task Admin_nao_ve_dados_de_dentro_das_lojas_e_dono_nao_ve_o_admin()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var admin = await AdminAsync();
        var dono = await api.LogarAsync(loja.EmailDono);

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/clientes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/vendas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await dono.GetAsync("/admin/lojas")).StatusCode);
        var eu = await admin.GetFromJsonAsync<JsonElement>("/eu");
        Assert.Equal("Admin", eu.GetProperty("usuario").GetProperty("perfil").GetString());
    }

    private static object NovaLojaPedido(string email, string cnpj, string? senha = null) => new
    {
        nomeFantasia = "Casa Nova", documento = cnpj, cidade = "Campinas", uf = "sp", telefone = "19 99999-0000",
        donoNome = "Rita", donoEmail = email, donoSenha = senha, valorMensal = 99.90m,
    };

    private static string Email(string nome) => $"{nome}-{Guid.NewGuid():N}"[..(nome.Length + 9)] + "@teste.com";

    private static string Cnpj() => Random.Shared.NextInt64(10_000_000_000_000, 99_999_999_999_999).ToString();

    [FactComBanco]
    public async Task Admin_cria_loja_com_senha_gerada_e_o_dono_consegue_entrar()
    {
        var admin = await AdminAsync();
        var email = Email("rita");

        var r = await admin.PostAsJsonAsync("/admin/lojas", NovaLojaPedido(email, "12.345.678/0001-" + Random.Shared.Next(10, 99)));

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var criada = (await r.Content.ReadFromJsonAsync<LojaCriadaResposta>(ApiFixture.Json))!;
        Assert.Equal(SituacaoAssinatura.EmTeste, criada.Loja.Situacao); // 30 dias de teste por padrão
        Assert.Equal(99.90m, criada.Loja.ValorMensal);
        Assert.Equal("SP", criada.Loja.UF);
        Assert.Equal(14, criada.Loja.Documento.Length);
        Assert.NotNull(criada.SenhaGerada);
        var dono = await api.LogarAsync(email, criada.SenhaGerada!);
        Assert.Equal(HttpStatusCode.OK, (await dono.GetAsync("/eu")).StatusCode);
    }

    [FactComBanco]
    public async Task Senha_informada_pelo_admin_nao_volta_na_resposta()
    {
        var admin = await AdminAsync();
        var email = Email("rita");

        var criada = (await (await admin.PostAsJsonAsync("/admin/lojas", NovaLojaPedido(email, Cnpj(), "senha-da-rita-1")))
            .Content.ReadFromJsonAsync<LojaCriadaResposta>(ApiFixture.Json))!;

        Assert.Null(criada.SenhaGerada);
        Assert.Equal(HttpStatusCode.OK, (await (await api.LogarAsync(email, "senha-da-rita-1")).GetAsync("/eu")).StatusCode);
    }

    [FactComBanco]
    public async Task Email_ou_documento_repetido_e_recusado()
    {
        var existente = await LojaDeTeste.CriarAsync(api.Conexao);
        var admin = await AdminAsync();
        var cnpj = Cnpj();
        (await admin.PostAsJsonAsync("/admin/lojas", NovaLojaPedido(Email("a"), cnpj))).EnsureSuccessStatusCode();

        var emailRepetido = await admin.PostAsJsonAsync("/admin/lojas", NovaLojaPedido(existente.EmailVendedor, Cnpj()));
        var documentoRepetido = await admin.PostAsJsonAsync("/admin/lojas", NovaLojaPedido(Email("b"), cnpj));
        var documentoInvalido = await admin.PostAsJsonAsync("/admin/lojas", NovaLojaPedido(Email("c"), "123"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, emailRepetido.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, documentoRepetido.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, documentoInvalido.StatusCode);
    }

    [FactComBanco]
    public async Task Admin_corrige_dados_da_loja_e_e_mail_do_dono()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var admin = await AdminAsync();
        var novoEmail = Email("novo");

        var dados = await admin.PutAsJsonAsync($"/admin/lojas/{loja.LojaId}",
            new { nomeFantasia = "Nome Corrigido", documento = Cnpj(), cidade = "Santos", uf = "SP", telefone = (string?)null });
        var dono = await admin.PutAsJsonAsync($"/admin/lojas/{loja.LojaId}/dono", new { nome = "Dona Corrigida", email = novoEmail });

        Assert.Equal(HttpStatusCode.OK, dados.StatusCode);
        Assert.Equal(HttpStatusCode.OK, dono.StatusCode);
        var atual = await Loja(admin, loja.LojaId);
        Assert.Equal("Nome Corrigido", atual.NomeFantasia);
        Assert.Equal(novoEmail, atual.DonoEmail);
        await api.LogarAsync(novoEmail); // entra com o e-mail novo e a mesma senha
    }

    [FactComBanco]
    public async Task Admin_gera_senha_nova_para_o_dono_e_a_antiga_para_de_valer()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var admin = await AdminAsync();
        var dono = await api.LogarAsync(loja.EmailDono);

        var r = await admin.PostAsync($"/admin/lojas/{loja.LojaId}/dono/senha", null);
        var porDono = await dono.PostAsync($"/admin/lojas/{loja.LojaId}/dono/senha", null);

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, porDono.StatusCode);
        var nova = (await r.Content.ReadFromJsonAsync<SenhaNovaResposta>(ApiFixture.Json))!;
        Assert.Equal(loja.EmailDono, nova.Email);
        Assert.True(nova.Senha.Length >= 8);
        var antiga = await api.Fabrica.CreateClient().PostAsJsonAsync("/auth/login", new { email = loja.EmailDono, senha = LojaDeTeste.Senha });
        Assert.Equal(HttpStatusCode.Unauthorized, antiga.StatusCode);
        await api.LogarAsync(loja.EmailDono, nova.Senha);
    }

    [FactComBanco]
    public async Task Trocar_o_valor_vale_para_as_proximas_mensalidades()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var admin = await AdminAsync();

        var r = await admin.PutAsJsonAsync($"/admin/lojas/{loja.LojaId}/plano", new { valorMensal = 89.90m });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal(89.90m, (await Loja(admin, loja.LojaId)).ValorMensal);
    }
}
