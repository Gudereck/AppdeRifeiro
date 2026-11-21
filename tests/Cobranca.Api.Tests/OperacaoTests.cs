using System.Net;
using Cobranca.Api.Tests.Infra;

namespace Cobranca.Api.Tests;

/// <summary>Cadastros, estoque, rota, visitas, agenda, despesas, fechamento e o painel do administrador.</summary>
[Collection(ColecaoApi.Nome)]
public class OperacaoTests(ApiDeTeste api)
{
    [FatoComBanco]
    public async Task Cliente_exige_nome_telefone_e_endereco_e_cpf_nao_repete()
    {
        var loja = await LojaDeTeste.Criar(api);
        (await loja.VendedorA.Post("/clientes", new { nome = "Sem endereço", telefone = "1199" })).Esperar(HttpStatusCode.UnprocessableEntity);
        (await loja.VendedorA.Post("/clientes", new
        {
            nome = "", telefone = "1199", endereco = new { logradouro = "Rua A", numero = "1", bairro = "Centro" },
        })).Esperar(HttpStatusCode.UnprocessableEntity);

        var cpf = new { nome = "Ana", telefone = "1199", cpf = "123.456.789-01", endereco = new { logradouro = "Rua A", numero = "1", bairro = "Centro" } };
        var criado = (await loja.VendedorA.Post("/clientes", cpf)).Esperar(HttpStatusCode.Created).Json!;
        Assert.Equal("12345678901", criado["cpf"].Txt());
        Assert.Equal("São Paulo", criado["endereco"]!["cidade"].Txt()); // cidade da loja quando vem vazia
        (await loja.VendedorB.Post("/clientes", cpf)).Esperar(HttpStatusCode.Conflict);

        // Alterar o endereço apaga a localização antiga (RN-15).
        var id = await loja.Cliente();
        var alterado = (await loja.VendedorA.Put($"/clientes/{id}", new
        {
            nome = "Dona Rosa", telefone = "11988887777", endereco = new { logradouro = "Rua Nova", numero = "99", bairro = "Vila" },
        })).Esperar(HttpStatusCode.OK).Json!;
        Assert.Null(alterado["latitude"]);
        (await loja.VendedorA.Put($"/clientes/{id}", new
        {
            nome = "Dona Rosa", telefone = "1198", endereco = new { logradouro = "", numero = "99", bairro = "Vila" },
        })).Esperar(HttpStatusCode.UnprocessableEntity);
    }

    [FatoComBanco]
    public async Task Estoque_por_local_entrada_ajuste_transferencia_e_avaria()
    {
        var loja = await LojaDeTeste.Criar(api);
        var produto = await loja.Produto(noDeposito: 20, comVendedorA: 5);
        var deposito = await loja.Local("Deposito");
        var carro = await loja.Local("Vendedor", loja.VendedorAId);
        Assert.Equal(15, await loja.Saldo(produto, deposito));
        Assert.Equal(5, await loja.Saldo(produto, carro));

        (await loja.Dono.Post("/estoque/ajustes", new { produtoId = produto, localId = deposito, quantidadeContada = 12 })).Esperar(HttpStatusCode.OK);
        Assert.Equal(12, await loja.Saldo(produto, deposito));

        // O vendedor registra avaria só no próprio estoque.
        (await loja.VendedorA.Post("/estoque/avarias", new { produtoId = produto, localId = deposito, quantidade = 1 })).Esperar(HttpStatusCode.Forbidden);
        (await loja.VendedorA.Post("/estoque/avarias", new { produtoId = produto, quantidade = 2 })).Esperar(HttpStatusCode.OK);
        Assert.Equal(3, await loja.Saldo(produto, carro));
        Assert.Equal(2, await loja.Saldo(produto, await loja.Local("Avariados")));

        var lista = (await loja.VendedorA.Get($"/produtos/{produto}")).Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal(15, lista["estoqueDisponivel"]!.GetValue<int>()); // 12 no depósito + 3 no carro
        Assert.Equal(2, lista["estoqueAvariado"]!.GetValue<int>());
        Assert.Equal(3, lista["estoqueComigo"]!.GetValue<int>());

        (await loja.Dono.Post("/estoque/entradas", new { produtoId = produto, quantidade = 0 })).Esperar(HttpStatusCode.UnprocessableEntity);
    }

    [FatoComBanco]
    public async Task Rota_so_com_clientes_do_vendedor_com_localizacao_e_regravar_substitui()
    {
        var loja = await LojaDeTeste.Criar(api);
        var comMapa = await loja.Cliente(nome: "Com mapa");
        var semMapa = await loja.Cliente(nome: "Sem mapa", comLocalizacao: false);
        var doOutro = await loja.Cliente(loja.VendedorB, nome: "Do B");
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3));

        object Rota(params Guid[] clientes) => new
        {
            data = hoje, distanciaKm = 12.345m, paradas = clientes.Select((c, i) => new { clienteId = c, chegadaPrevista = $"09:{i:00}" }),
        };
        Assert.Equal("RN-15", (await loja.VendedorA.Post("/rotas", Rota(semMapa))).Esperar(HttpStatusCode.UnprocessableEntity).Json!["regra"].Txt());
        Assert.Equal("RN-33", (await loja.VendedorA.Post("/rotas", Rota(doOutro))).Esperar(HttpStatusCode.UnprocessableEntity).Json!["regra"].Txt());
        Assert.Equal("RN-34", (await loja.VendedorA.Post("/rotas", Rota(comMapa, comMapa))).Esperar(HttpStatusCode.UnprocessableEntity).Json!["regra"].Txt());

        var rota = (await loja.VendedorA.Post("/rotas", Rota(comMapa))).Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal(12.35m, rota["distanciaKm"].Dec());
        Assert.Equal("09:00", rota["paradas"]![0]!["chegadaPrevista"].Txt());
        (await loja.VendedorA.Post("/rotas", Rota())).Esperar(HttpStatusCode.OK); // substitui a do dia
        Assert.Empty((await loja.VendedorA.Get($"/rotas?data={hoje:yyyy-MM-dd}")).Esperar(HttpStatusCode.OK).Json!["paradas"]!.AsArray());
    }

    [FatoComBanco]
    public async Task Visita_lembrete_e_despesa_do_vendedor()
    {
        var loja = await LojaDeTeste.Criar(api);
        var cliente = await loja.Cliente();

        (await loja.VendedorA.Post("/visitas", new { clienteId = cliente, resultado = "PediuPrazo" })).Esperar(HttpStatusCode.UnprocessableEntity);
        (await loja.VendedorA.Post("/visitas", new
        {
            clienteId = cliente, resultado = "PediuPrazo", voltarEm = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3), latitude = -23.5, longitude = -46.6,
        })).Esperar(HttpStatusCode.Created);
        (await loja.VendedorB.Post("/visitas", new { clienteId = cliente, resultado = "Ausente" })).Esperar(HttpStatusCode.NotFound);
        Assert.Single((await loja.VendedorA.Get($"/visitas?clienteId={cliente}")).Json!.AsArray());

        var lembrete = (await loja.VendedorA.Post("/lembretes", new { quando = DateTimeOffset.UtcNow.AddDays(1), texto = "Voltar na Dona Rosa", clienteId = cliente }))
            .Esperar(HttpStatusCode.Created).Id;
        (await loja.VendedorB.Post($"/lembretes/{lembrete}/concluir")).Esperar(HttpStatusCode.NotFound);
        (await loja.VendedorA.Post($"/lembretes/{lembrete}/concluir")).Esperar(HttpStatusCode.OK);
        Assert.Empty((await loja.VendedorA.Get("/lembretes")).Json!.AsArray());

        var categorias = (await loja.VendedorA.Get("/despesas/categorias")).Esperar(HttpStatusCode.OK).Json!.AsArray();
        var combustivel = categorias.First(c => c!["nome"].Txt() == "Combustível")!["id"].Gid();
        var hoje = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3));
        (await loja.VendedorA.Post("/despesas", new { categoriaId = combustivel, valor = 45.5m, data = hoje })).Esperar(HttpStatusCode.Created);
        (await loja.VendedorA.Post("/despesas", new { categoriaId = combustivel, valor = 10m, data = hoje.AddDays(2) })).Esperar(HttpStatusCode.UnprocessableEntity);
        Assert.Empty((await loja.VendedorB.Get("/despesas")).Json!.AsArray()); // cada um vê as suas
        Assert.Single((await loja.Dono.Get($"/despesas?usuarioId={loja.VendedorAId}")).Json!.AsArray());
    }

    [FatoComBanco]
    public async Task Fechamento_confere_o_periodo_e_trava_novos_lancamentos()
    {
        var loja = await LojaDeTeste.Criar(api);
        var venda = await loja.VendaCrediario(await loja.Cliente(), await loja.Produto(preco: 100m), entrada: 20m, parcelas: 2); // 80 em 2 × 40
        var parcelas = venda["parcelas"]!.AsArray();
        (await loja.VendedorA.Post($"/parcelas/{parcelas[0]!["id"].Gid()}/pagamentos", new { valor = 40m, forma = "Pix" })).Esperar(HttpStatusCode.OK);
        var combustivel = (await loja.VendedorA.Get("/despesas/categorias")).Json!.AsArray()[0]!["id"].Gid();
        var ontem = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3)).AddDays(-1);
        var hoje = ontem.AddDays(1);
        (await loja.VendedorA.Post("/despesas", new { categoriaId = combustivel, valor = 15m, data = hoje })).Esperar(HttpStatusCode.Created);

        var previa = (await loja.Dono.Get($"/fechamentos/previa?vendedorId={loja.VendedorAId}&inicio={ontem:yyyy-MM-dd}&fim={hoje:yyyy-MM-dd}"))
            .Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal(1, previa["vendasCrediario"]!.GetValue<int>());
        Assert.Equal(20m, previa["entradas"].Dec());
        Assert.Equal(40m, previa["recebido"].Dec());
        Assert.Equal(15m, previa["despesas"].Dec());
        Assert.Equal(45m, previa["liquido"].Dec()); // 40 + 20 − 15
        (await loja.VendedorA.Get($"/fechamentos/previa?vendedorId={loja.VendedorAId}&inicio={ontem:yyyy-MM-dd}&fim={hoje:yyyy-MM-dd}"))
            .Esperar(HttpStatusCode.Forbidden);

        (await loja.Dono.Post("/fechamentos", new { vendedorId = loja.VendedorAId, inicio = ontem, fim = hoje })).Esperar(HttpStatusCode.Created);
        (await loja.Dono.Post("/fechamentos", new { vendedorId = loja.VendedorAId, inicio = hoje, fim = hoje })).Esperar(HttpStatusCode.UnprocessableEntity);

        // Nada mais entra para o vendedor nesse período.
        (await loja.VendedorA.Post($"/parcelas/{parcelas[1]!["id"].Gid()}/pagamentos", new { valor = 10m, forma = "Pix" })).Esperar(HttpStatusCode.UnprocessableEntity);
        (await loja.VendedorA.Post("/despesas", new { categoriaId = combustivel, valor = 5m, data = hoje })).Esperar(HttpStatusCode.UnprocessableEntity);
    }

    [FatoComBanco]
    public async Task Admin_cria_loja_cobra_mensalidade_e_atraso_bloqueia_vendas()
    {
        var loja = await LojaDeTeste.Criar(api);
        // Assinatura que começou há 3 meses, com o teste já acabado.
        var inicio = DateOnly.FromDateTime(DateTime.UtcNow).AddMonths(-3);
        await api.Sql("UPDATE \"Assinaturas\" SET \"Inicio\" = @i, \"FimTeste\" = @f WHERE \"LojaId\" = @l",
            ("i", inicio), ("f", inicio.AddDays(14)), ("l", loja.LojaId));
        var admin = await api.Admin();
        var cliente = await loja.Cliente();
        var produto = await loja.Produto();

        var detalhe = (await admin.Get($"/admin/lojas/{loja.LojaId}")).Esperar(HttpStatusCode.OK).Json!;
        Assert.StartsWith("dono-", detalhe["loja"]!["donoEmail"].Txt());

        // Mensalidade de dois meses atrás, sem pagar: a loja fica atrasada (RN-03) e não cria vendas (RN-04).
        var mes = DateTime.UtcNow.AddMonths(-2);
        var mensalidade = (await admin.Post($"/admin/lojas/{loja.LojaId}/mensalidades", new { ano = mes.Year, mes = mes.Month }))
            .Esperar(HttpStatusCode.Created).Id;
        (await admin.Post($"/admin/lojas/{loja.LojaId}/mensalidades", new { ano = mes.Year, mes = mes.Month })).Esperar(HttpStatusCode.UnprocessableEntity);
        Assert.Equal("Atrasada", (await loja.Dono.Get("/loja")).Json!["situacaoAssinatura"].Txt());

        var bloqueada = await loja.VendedorA.Post("/vendas", new
        {
            modalidade = "Crediario", clienteId = cliente, itens = new[] { new { produtoId = produto, quantidade = 1 } },
            entrada = 0m, frequencia = "Mensal", quantidadeParcelas = 1, primeiroVencimento = DateOnly.FromDateTime(DateTime.UtcNow),
        });
        Assert.Equal("RN-04", bloqueada.Esperar(HttpStatusCode.UnprocessableEntity).Json!["regra"].Txt());

        (await admin.Post($"/admin/mensalidades/{mensalidade}/pagamento", new { })).Esperar(HttpStatusCode.OK);
        Assert.Equal("Ativa", (await loja.Dono.Get("/loja")).Json!["situacaoAssinatura"].Txt());
        await loja.VendaCrediario(cliente, produto);
    }

    [FatoComBanco]
    public async Task Configuracoes_da_loja_respeitam_a_multa_maxima()
    {
        var loja = await LojaDeTeste.Criar(api);
        var r = await loja.Dono.Put("/loja/configuracoes", new
        {
            multaEJurosAtivos = true, percentualMulta = 5m, percentualJurosMensal = 1m, minutosPorVisita = 12,
        });
        Assert.Equal("RN-30", r.Esperar(HttpStatusCode.UnprocessableEntity).Json!["regra"].Txt());
        var ok = (await loja.Dono.Put("/loja/configuracoes", new
        {
            multaEJurosAtivos = true, percentualMulta = 2m, percentualJurosMensal = 1m, minutosPorVisita = 12, chavePix = "loja@pix.com",
        })).Esperar(HttpStatusCode.OK).Json!;
        Assert.Equal(12, ok["minutosPorVisita"]!.GetValue<int>());
        Assert.Equal("loja@pix.com", (await loja.VendedorA.Get("/loja")).Json!["chavePix"].Txt());
    }
}
