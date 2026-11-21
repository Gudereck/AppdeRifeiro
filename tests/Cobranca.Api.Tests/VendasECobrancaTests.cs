using System.Net;
using Cobranca.Api.Tests.Infra;

namespace Cobranca.Api.Tests;

/// <summary>Vendas, consignado, trocas e cobrança pela API, com o banco de verdade.</summary>
[Collection(ColecaoApi.Nome)]
public class VendasECobrancaTests(ApiDeTeste api)
{
    [FatoComBanco]
    public async Task Crediario_usa_o_preco_do_cadastro_gera_parcelas_e_baixa_o_estoque_do_vendedor()
    {
        var loja = await LojaDeTeste.Criar(api);
        var cliente = await loja.Cliente();
        var produto = await loja.Produto(preco: 100m, comVendedorA: 10);

        // O pedido tenta mandar preço: é ignorado (RN-17).
        var venda = (await loja.VendedorA.Post("/vendas", new
        {
            modalidade = "Crediario", clienteId = cliente, entrada = 50m, frequencia = "Mensal", quantidadeParcelas = 3,
            primeiroVencimento = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30),
            itens = new[] { new { produtoId = produto, quantidade = 2, precoUnitario = 0.01m } },
        })).Esperar(HttpStatusCode.Created).Json!;

        Assert.Equal(200m, venda["total"].Dec());
        Assert.Equal(150m, venda["valorParcelado"].Dec());
        var parcelas = venda["parcelas"]!.AsArray();
        Assert.Equal(3, parcelas.Count);
        Assert.Equal(150m, parcelas.Sum(p => p!["valor"].Dec())); // RN-22: soma exata
        Assert.Equal(100m, venda["itens"]![0]!["precoUnitario"].Dec());
        Assert.Equal(8, await loja.Saldo(produto, await loja.Local("Vendedor", loja.VendedorAId)));
    }

    [FatoComBanco]
    public async Task Reenviar_a_mesma_venda_nao_duplica()
    {
        var loja = await LojaDeTeste.Criar(api);
        var cliente = await loja.Cliente();
        var produto = await loja.Produto();
        var id = Guid.NewGuid();
        await loja.VendaCrediario(cliente, produto, id: id);
        var deNovo = await loja.VendedorA.Post("/vendas", new
        {
            id, modalidade = "Crediario", clienteId = cliente, itens = new[] { new { produtoId = produto, quantidade = 1 } },
            entrada = 0m, frequencia = "Mensal", quantidadeParcelas = 2, primeiroVencimento = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30),
        });
        deNovo.Esperar(HttpStatusCode.OK);
        Assert.Single((await loja.Dono.Get("/vendas")).Json!.AsArray());
        Assert.Equal(9, await loja.Saldo(produto, await loja.Local("Vendedor", loja.VendedorAId))); // baixou uma vez só
    }

    [FatoComBanco]
    public async Task Regras_da_venda_viram_422_com_o_codigo_da_regra()
    {
        var loja = await LojaDeTeste.Criar(api);
        var cliente = await loja.Cliente();
        var produto = await loja.Produto(preco: 100m);

        var entradaDemais = await loja.VendedorA.Post("/vendas", new
        {
            modalidade = "Crediario", clienteId = cliente, itens = new[] { new { produtoId = produto, quantidade = 1 } },
            entrada = 100m, frequencia = "Mensal", quantidadeParcelas = 1, primeiroVencimento = DateOnly.FromDateTime(DateTime.UtcNow),
        });
        entradaDemais.Esperar(HttpStatusCode.UnprocessableEntity);
        Assert.Equal("RN-19", entradaDemais.Json!["regra"].Txt());

        var parcelasDemais = await loja.VendedorA.Post("/vendas", new
        {
            modalidade = "Crediario", clienteId = cliente, itens = new[] { new { produtoId = produto, quantidade = 1 } },
            entrada = 0m, frequencia = "Mensal", quantidadeParcelas = 13, primeiroVencimento = DateOnly.FromDateTime(DateTime.UtcNow),
        });
        parcelasDemais.Esperar(HttpStatusCode.UnprocessableEntity);
        Assert.Equal("RN-20", parcelasDemais.Json!["regra"].Txt());

        (await loja.Dono.Post($"/produtos/{produto}/desativar")).Esperar(HttpStatusCode.OK);
        var foraDoCatalogo = await loja.VendedorA.Post("/vendas", new
        {
            modalidade = "Crediario", clienteId = cliente, itens = new[] { new { produtoId = produto, quantidade = 1 } },
            entrada = 0m, frequencia = "Mensal", quantidadeParcelas = 1, primeiroVencimento = DateOnly.FromDateTime(DateTime.UtcNow),
        });
        Assert.Equal("RN-13", foraDoCatalogo.Esperar(HttpStatusCode.UnprocessableEntity).Json!["regra"].Txt());
    }

    [FatoComBanco]
    public async Task Pagamento_respeita_o_saldo_e_nao_cobra_duas_vezes()
    {
        var loja = await LojaDeTeste.Criar(api);
        var venda = await loja.VendaCrediario(await loja.Cliente(), await loja.Produto(preco: 100m), parcelas: 2);
        var parcela = venda["parcelas"]![0]!["id"].Gid();
        var url = $"/parcelas/{parcela}/pagamentos";

        var demais = await loja.VendedorA.Post(url, new { valor = 50.01m, forma = "Dinheiro" });
        Assert.Equal("RN-26", demais.Esperar(HttpStatusCode.UnprocessableEntity).Json!["regra"].Txt());
        var tresCasas = await loja.VendedorA.Post(url, new { valor = 10.001m, forma = "Pix" });
        Assert.Equal("RN-21", tresCasas.Esperar(HttpStatusCode.UnprocessableEntity).Json!["regra"].Txt());

        var id = Guid.NewGuid();
        var parcial = (await loja.VendedorA.Post(url, new { id, valor = 20m, forma = "Pix" })).Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal("Parcial", parcial["parcela"]!["status"].Txt());
        (await loja.VendedorA.Post(url, new { id, valor = 20m, forma = "Pix" })).Esperar(HttpStatusCode.OK); // reenvio
        var depois = (await loja.VendedorA.Post(url, new { valor = 30m, forma = "Dinheiro" })).Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal(50m, depois["parcela"]!["valorPago"].Dec()); // 20 + 30: o reenvio não contou
        Assert.Equal("Paga", depois["parcela"]!["status"].Txt());
        Assert.Equal(2, depois["parcela"]!["pagamentos"]!.AsArray().Count);

        var futuro = await loja.VendedorA.Post($"/parcelas/{venda["parcelas"]![1]!["id"].Gid()}/pagamentos",
            new { valor = 10m, forma = "Pix", recebidoEm = DateTimeOffset.UtcNow.AddDays(2) });
        futuro.Esperar(HttpStatusCode.UnprocessableEntity);
    }

    [FatoComBanco]
    public async Task Dois_pagamentos_ao_mesmo_tempo_nao_passam_do_saldo()
    {
        var loja = await LojaDeTeste.Criar(api);
        var venda = await loja.VendaCrediario(await loja.Cliente(), await loja.Produto(preco: 100m), parcelas: 1);
        var parcela = venda["parcelas"]![0]!["id"].Gid();
        var outroAparelho = await api.Entrar(loja.EmailVendedorA, LojaDeTeste.SenhaPadrao);

        // Dois aparelhos recebendo a parcela inteira no mesmo instante: só um pode passar.
        var respostas = await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
            (i % 2 == 0 ? loja.VendedorA : outroAparelho).Post($"/parcelas/{parcela}/pagamentos", new { valor = 100m, forma = "Dinheiro" })));
        Assert.Single(respostas, r => r.Status == HttpStatusCode.OK);
        Assert.All(respostas.Where(r => r.Status != HttpStatusCode.OK),
            r => Assert.Contains(r.Status, new[] { HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity }));

        var final = (await loja.Dono.Get($"/vendas/{venda["id"].Gid()}")).Json!["parcelas"]![0]!;
        Assert.Equal(100m, final["valorPago"].Dec());
    }

    [FatoComBanco]
    public async Task Venda_quitada_quando_todas_as_parcelas_sao_pagas()
    {
        var loja = await LojaDeTeste.Criar(api);
        var venda = await loja.VendaCrediario(await loja.Cliente(), await loja.Produto(preco: 80m), parcelas: 1);
        var r = (await loja.VendedorA.Post($"/parcelas/{venda["parcelas"]![0]!["id"].Gid()}/pagamentos", new { valor = 80m, forma = "Debito" }))
            .Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal("Quitada", r["situacaoVenda"].Txt());
    }

    [FatoComBanco]
    public async Task Consignado_acerto_devolve_o_que_sobrou_e_gera_a_divida()
    {
        var loja = await LojaDeTeste.Criar(api);
        var cliente = await loja.Cliente();
        var produto = await loja.Produto(preco: 30m, comVendedorA: 10);
        var carro = await loja.Local("Vendedor", loja.VendedorAId);

        var venda = (await loja.VendedorA.Post("/vendas", new
        {
            modalidade = "Consignado", clienteId = cliente, previsaoAcerto = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(15),
            itens = new[] { new { produtoId = produto, quantidade = 5 } },
        })).Esperar(HttpStatusCode.Created).Json!;
        Assert.Equal("AguardandoAcerto", venda["situacao"].Txt());
        Assert.Empty(venda["parcelas"]!.AsArray());
        Assert.Equal(5, await loja.Saldo(produto, carro));

        var item = venda["itens"]![0]!["id"].Gid();
        var acertada = (await loja.VendedorA.Post($"/vendas/{venda["id"].Gid()}/acerto", new
        {
            itens = new[] { new { itemVendaId = item, quantidadeVendida = 3, quantidadeBrinde = 1 } }, desconto = 10m, quantidadeParcelas = 1,
        })).Esperar(HttpStatusCode.OK).Json!;

        Assert.Equal(80m, acertada["acerto"]!["valorAPagar"].Dec()); // 3 × 30 − 10
        Assert.Equal(80m, acertada["parcelas"]![0]!["valor"].Dec());
        Assert.Equal("Ativa", acertada["situacao"].Txt());
        Assert.Equal(6, await loja.Saldo(produto, carro)); // 1 voltou (5 − 3 vendidos − 1 brinde)

        (await loja.VendedorA.Post($"/vendas/{venda["id"].Gid()}/acerto", new
        {
            itens = new[] { new { itemVendaId = item, quantidadeVendida = 1, quantidadeBrinde = 0 } }, desconto = 0m,
        })).Esperar(HttpStatusCode.UnprocessableEntity); // acerto só uma vez
    }

    [FatoComBanco]
    public async Task Devolucao_com_credito_e_troca_com_abatimento()
    {
        var loja = await LojaDeTeste.Criar(api);
        var cliente = await loja.Cliente();
        var produto = await loja.Produto(preco: 50m, comVendedorA: 10);
        var carro = await loja.Local("Vendedor", loja.VendedorAId);
        var venda = await loja.VendaCrediario(cliente, produto, quantidade: 2, parcelas: 2); // 100 em 2 × 50
        var vendaId = venda["id"].Gid();
        var item = venda["itens"]![0]!["id"].Gid();

        // Devolução de 1 com defeito: vai para os avariados e vira crédito (RN-48, RN-52).
        var r = (await loja.VendedorA.Post($"/vendas/{vendaId}/ocorrencias", new
        {
            itemVendaId = item, tipo = "Devolucao", quantidade = 1, comDefeito = true, motivo = "Veio riscada", acerto = "Credito", valor = 50m,
        })).Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal(1, r["itens"]![0]!["quantidadeDevolvida"]!.GetValue<int>());
        Assert.Equal(1, await loja.Saldo(produto, await loja.Local("Avariados")));
        Assert.Equal(50m, (await loja.VendedorA.Get($"/clientes/{cliente}")).Json!["creditoDisponivel"].Dec());

        // Troca do outro pelo mesmo produto, abatendo 20 do que falta pagar.
        var troca = (await loja.VendedorA.Post($"/vendas/{vendaId}/ocorrencias", new
        {
            itemVendaId = item, tipo = "TrocaMesmoProduto", quantidade = 1, comDefeito = false, motivo = "Cor errada", acerto = "AbaterSaldo", valor = 20m,
        })).Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal(80m, troca["saldo"].Dec());
        Assert.Equal(8, await loja.Saldo(produto, carro)); // 10 − 2 vendidos, +1 voltou, −1 entregue na troca

        (await loja.VendedorA.Post($"/vendas/{vendaId}/ocorrencias", new
        {
            itemVendaId = item, tipo = "Devolucao", quantidade = 1, comDefeito = false, motivo = "x", acerto = "AbaterSaldo", valor = 500m,
        })).Esperar(HttpStatusCode.UnprocessableEntity); // abater mais do que deve
    }

    [FatoComBanco]
    public async Task Credito_do_cliente_entra_como_entrada_da_proxima_venda()
    {
        var loja = await LojaDeTeste.Criar(api);
        var cliente = await loja.Cliente();
        var produto = await loja.Produto(preco: 50m);
        var venda = await loja.VendaCrediario(cliente, produto, quantidade: 1, parcelas: 1);
        (await loja.VendedorA.Post($"/vendas/{venda["id"].Gid()}/ocorrencias", new
        {
            itemVendaId = venda["itens"]![0]!["id"].Gid(), tipo = "Devolucao", quantidade = 1, comDefeito = false,
            motivo = "Arrependeu", acerto = "Credito", valor = 30m,
        })).Esperar(HttpStatusCode.OK);

        var credito = (await loja.VendedorA.Get($"/clientes/{cliente}/creditos")).Esperar(HttpStatusCode.OK).Json!.AsArray().Single()!;
        Assert.Equal(30m, credito["valor"].Dec());

        object NovaVenda(decimal entrada) => new
        {
            modalidade = "Crediario", clienteId = cliente, itens = new[] { new { produtoId = produto, quantidade = 1 } }, entrada,
            frequencia = "Mensal", quantidadeParcelas = 1, primeiroVencimento = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30),
            creditoIds = new[] { credito["id"].Gid() },
        };
        (await loja.VendedorA.Post("/vendas", NovaVenda(20m))).Esperar(HttpStatusCode.UnprocessableEntity); // crédito passa da entrada
        (await loja.VendedorA.Post("/vendas", NovaVenda(30m))).Esperar(HttpStatusCode.Created);
        Assert.Equal(0m, (await loja.VendedorA.Get($"/clientes/{cliente}")).Json!["creditoDisponivel"].Dec());
        (await loja.VendedorA.Post("/vendas", NovaVenda(30m))).Esperar(HttpStatusCode.UnprocessableEntity); // já usado (RN-52)
    }

    [FatoComBanco]
    public async Task Perda_sai_da_cobranca_e_so_o_dono_desfaz()
    {
        var loja = await LojaDeTeste.Criar(api);
        var venda = await loja.VendaCrediario(await loja.Cliente(), await loja.Produto(), parcelas: 1);
        var parcela = venda["parcelas"]![0]!["id"].Gid();

        (await loja.VendedorA.Post($"/parcelas/{parcela}/perda")).Esperar(HttpStatusCode.OK);
        Assert.Empty((await loja.VendedorA.Get("/parcelas")).Json!.AsArray());
        Assert.Single((await loja.VendedorA.Get("/parcelas?situacao=Perdidas")).Json!.AsArray());
        (await loja.VendedorA.Post($"/parcelas/{parcela}/pagamentos", new { valor = 1m, forma = "Pix" })).Esperar(HttpStatusCode.UnprocessableEntity);
        (await loja.VendedorA.Delete($"/parcelas/{parcela}/perda")).Esperar(HttpStatusCode.Forbidden);
        (await loja.Dono.Delete($"/parcelas/{parcela}/perda")).Esperar(HttpStatusCode.OK);
        Assert.Single((await loja.VendedorA.Get("/parcelas")).Json!.AsArray());
    }

    [FatoComBanco]
    public async Task Painel_soma_o_que_falta_e_o_que_ja_entrou()
    {
        var loja = await LojaDeTeste.Criar(api);
        var venda = await loja.VendaCrediario(await loja.Cliente(), await loja.Produto(preco: 100m), entrada: 10m, parcelas: 3); // 90 em 3 × 30
        (await loja.VendedorA.Post($"/parcelas/{venda["parcelas"]![0]!["id"].Gid()}/pagamentos", new { valor = 30m, forma = "Pix" })).Esperar(HttpStatusCode.OK);

        var painel = (await loja.Dono.Get("/painel")).Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal(60m, painel["faltaReceber"].Dec());
        Assert.Equal(2, painel["parcelasEmAberto"]!.GetValue<int>());
        Assert.Equal(40m, painel["jaRecebido"].Dec()); // entrada + 1 parcela
        Assert.Equal(100m, painel["totalVendido"].Dec());
        Assert.Equal(0m, (await loja.VendedorB.Get("/painel")).Json!["faltaReceber"].Dec()); // carteira do B está vazia
    }

    [FatoComBanco]
    public async Task Foto_so_vale_se_for_da_propria_loja_e_do_tipo_certo()
    {
        var loja = await LojaDeTeste.Criar(api);
        var venda = await loja.VendaCrediario(await loja.Cliente(), await loja.Produto(), parcelas: 1);
        var url = $"/parcelas/{venda["parcelas"]![0]!["id"].Gid()}/pagamentos";
        var arquivo = $"{Guid.NewGuid():N}.jpg";

        (await loja.VendedorA.Post(url, new { valor = 1m, forma = "Pix", fotoReciboUrl = "https://site-estranho.com/x.jpg" }))
            .Esperar(HttpStatusCode.UnprocessableEntity);
        (await loja.VendedorA.Post(url, new { valor = 1m, forma = "Pix", fotoReciboUrl = $"/fotos/{Guid.NewGuid()}/recibos/{arquivo}" }))
            .Esperar(HttpStatusCode.UnprocessableEntity); // outra loja
        (await loja.VendedorA.Post(url, new { valor = 1m, forma = "Pix", fotoReciboUrl = $"/fotos/{loja.LojaId}/produtos/{arquivo}" }))
            .Esperar(HttpStatusCode.UnprocessableEntity); // tipo errado
        var ok = (await loja.VendedorA.Post(url, new { valor = 1m, forma = "Pix", fotoReciboUrl = $"/fotos/{loja.LojaId}/recibos/{arquivo}" }))
            .Esperar(HttpStatusCode.OK).Json!;
        Assert.EndsWith(arquivo, ok["parcela"]!["pagamentos"]![0]!["fotoReciboUrl"].Txt());
    }
}
