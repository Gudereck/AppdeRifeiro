using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cobranca.Api.Endpoints;
using Cobranca.Domain;

namespace Cobranca.Api.Tests;

/// <summary>O que o vendedor faz na rua: ver o estoque, abrir venda, receber pagamento.</summary>
[Collection("api")]
public class VendedorTests(ApiFixture api)
{
    private static async Task<T> Ler<T>(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<T>(ApiFixture.Json))!;

    [FactComBanco]
    public async Task Vendedor_ve_o_estoque_da_loja_mas_nao_os_produtos_inativos()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var produtos = await vendedor.GetFromJsonAsync<List<ProdutoResposta>>("/produtos", ApiFixture.Json);

        Assert.Equal(["Panela", "Toalha"], produtos!.Select(p => p.Nome));
        var panela = produtos!.Single(p => p.Id == loja.PanelaId);
        Assert.Equal(5, panela.Estoque);
        Assert.False(panela.PrecisaReposicao);
        Assert.True(produtos!.Single(p => p.Id == loja.ToalhaId).PrecisaReposicao); // RN-12
        Assert.Equal(HttpStatusCode.NotFound, (await vendedor.GetAsync($"/produtos/{loja.InativoId}")).StatusCode);
    }

    [FactComBanco]
    public async Task Vendedor_nao_altera_estoque_nem_preco()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var entrada = await vendedor.PostAsJsonAsync($"/produtos/{loja.PanelaId}/entradas", new { quantidade = 10 });
        var preco = await vendedor.PutAsJsonAsync($"/produtos/{loja.PanelaId}", new { nome = "Panela", preco = 1m });

        Assert.Equal(HttpStatusCode.Forbidden, entrada.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, preco.StatusCode);
    }

    [FactComBanco]
    public async Task Dono_da_entrada_e_o_vendedor_ve_o_novo_saldo()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var dono = await api.LogarAsync(loja.EmailDono);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        (await dono.PostAsJsonAsync($"/produtos/{loja.ToalhaId}/entradas", new { quantidade = 12 })).EnsureSuccessStatusCode();
        (await dono.PostAsJsonAsync($"/produtos/{loja.PanelaId}/contagem", new { contagem = 3 })).EnsureSuccessStatusCode();

        var produtos = await vendedor.GetFromJsonAsync<List<ProdutoResposta>>("/produtos", ApiFixture.Json);
        Assert.Equal(12, produtos!.Single(p => p.Id == loja.ToalhaId).Estoque);
        // A contagem é do depósito (3); as 5 panelas que estão com o vendedor continuam contando no total.
        Assert.Equal(8, produtos!.Single(p => p.Id == loja.PanelaId).Estoque);
    }

    [FactComBanco]
    public async Task Vendedor_abre_venda_que_gera_parcelas_e_baixa_o_estoque()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var resposta = await vendedor.PostAsJsonAsync("/vendas", loja.NovaVenda(panelas: 2, entrada: 50m, parcelas: 3));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criada = await Ler<VendaCriadaResposta>(resposta);
        Assert.Equal(200m, criada.Venda.Total);
        Assert.Equal(150m, criada.Venda.ValorParcelado);
        Assert.Equal([50m, 50m, 50m], criada.Venda.Parcelas.Select(p => p.Valor));
        Assert.Equal(loja.VendedorId, criada.Venda.VendedorId);
        Assert.Equal(SituacaoVenda.Ativa, criada.Venda.Situacao);
        Assert.Empty(criada.Avisos);

        var panela = await vendedor.GetFromJsonAsync<ProdutoResposta>($"/produtos/{loja.PanelaId}", ApiFixture.Json);
        Assert.Equal(3, panela!.Estoque); // RN-11
    }

    [FactComBanco]
    public async Task Simulacao_mostra_as_parcelas_sem_gravar_nada()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var simulacao = await Ler<SimulacaoResposta>(await vendedor.PostAsJsonAsync("/vendas/simulacao", loja.NovaVenda(panelas: 1, parcelas: 3)));

        Assert.Equal([33.33m, 33.33m, 33.34m], simulacao.Parcelas.Select(p => p.Valor)); // RN-22
        Assert.Empty((await vendedor.GetFromJsonAsync<List<VendaResposta>>("/vendas", ApiFixture.Json))!);
        Assert.Equal(5, (await vendedor.GetFromJsonAsync<ProdutoResposta>($"/produtos/{loja.PanelaId}", ApiFixture.Json))!.Estoque);
    }

    [FactComBanco]
    public async Task Venda_sem_estoque_passa_com_aviso()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var resposta = await vendedor.PostAsJsonAsync("/vendas", loja.NovaVenda(panelas: 1, toalhas: 2));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode); // RN-12: pode ficar negativo
        var aviso = Assert.Single((await Ler<VendaCriadaResposta>(resposta)).Avisos);
        Assert.Equal(loja.ToalhaId, aviso.ProdutoId);
        Assert.Equal(-2, aviso.Estoque);
    }

    [FactComBanco]
    public async Task Reenvio_da_mesma_venda_pelo_celular_nao_duplica()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);
        var venda = loja.NovaVenda(id: Guid.CreateVersion7());

        var primeira = await vendedor.PostAsJsonAsync("/vendas", venda);
        var segunda = await vendedor.PostAsJsonAsync("/vendas", venda);

        Assert.Equal(HttpStatusCode.Created, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Single((await vendedor.GetFromJsonAsync<List<VendaResposta>>("/vendas", ApiFixture.Json))!);
        Assert.Equal(4, (await vendedor.GetFromJsonAsync<ProdutoResposta>($"/produtos/{loja.PanelaId}", ApiFixture.Json))!.Estoque);
    }

    [FactComBanco]
    public async Task Vendedor_nao_vende_para_cliente_de_outro_vendedor_nem_de_outra_loja()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var outraLoja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var doColega = await vendedor.PostAsJsonAsync("/vendas", loja.NovaVenda(clienteId: loja.ClienteDoOutroId));
        var deOutraLoja = await vendedor.PostAsJsonAsync("/vendas", loja.NovaVenda(clienteId: outraLoja.ClienteId));

        Assert.Equal(HttpStatusCode.NotFound, doColega.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deOutraLoja.StatusCode);
    }

    [FactComBanco]
    public async Task Venda_com_produto_inativo_e_recusada()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var resposta = await vendedor.PostAsJsonAsync("/vendas", new
        {
            clienteId = loja.ClienteId, itens = new[] { new { produtoId = loja.InativoId, quantidade = 1 } },
            entrada = 0, frequencia = "Mensal", quantidadeParcelas = 1,
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal("RN-13", (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("regra").GetString());
    }

    [FactComBanco]
    public async Task Loja_atrasada_nao_abre_venda()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao, SituacaoAssinatura.Atrasada);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var resposta = await vendedor.PostAsJsonAsync("/vendas", loja.NovaVenda());

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal("RN-04", (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("regra").GetString());
    }

    [FactComBanco]
    public async Task Pagamento_parcial_e_pagamento_acima_do_saldo()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);
        var venda = (await Ler<VendaCriadaResposta>(await vendedor.PostAsJsonAsync("/vendas", loja.NovaVenda(parcelas: 2)))).Venda;
        var parcela = venda.Parcelas[0].Id;

        var parcial = await Ler<VendaResposta>(await vendedor.PostAsJsonAsync($"/parcelas/{parcela}/pagamentos", new { valor = 20m }));
        var demais = await vendedor.PostAsJsonAsync($"/parcelas/{parcela}/pagamentos", new { valor = 31m });

        Assert.Equal(StatusParcela.Parcial, parcial.Parcelas[0].Status);
        Assert.Equal(30m, parcial.Parcelas[0].Saldo);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, demais.StatusCode); // RN-26
    }

    [FactComBanco]
    public async Task Vendedor_ve_so_os_proprios_clientes_e_o_dono_ve_todos()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);
        var dono = await api.LogarAsync(loja.EmailDono);

        var dele = await vendedor.GetFromJsonAsync<List<ClienteResposta>>("/clientes", ApiFixture.Json);
        var todos = await dono.GetFromJsonAsync<List<ClienteResposta>>("/clientes", ApiFixture.Json);

        Assert.Equal([loja.ClienteId], dele!.Select(c => c.Id));
        Assert.Equal(2, todos!.Count);
    }
}
