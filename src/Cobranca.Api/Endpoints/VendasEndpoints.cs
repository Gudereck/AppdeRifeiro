using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Endpoints;

/// <summary>VariacaoId: a cor/tamanho escolhidos. Pode faltar só em produto de variação única.</summary>
public record ItemPedido(Guid ProdutoId, int Quantidade, Guid? VariacaoId = null);

/// <summary>
/// Nova venda. Id e CriadaEm são opcionais: o celular manda os dele quando a venda foi feita offline (RN-40).
/// Crediário: sem PrimeiroVencimento, a 1ª parcela vence um período depois de hoje (7 dias, 15 dias ou 1 mês).
/// Consignado: a mercadoria fica com o cliente até PrevisaoAcerto; entrada e parcelas só nascem no acerto.
/// </summary>
public record VendaPedido(Guid? Id, Guid ClienteId, List<ItemPedido> Itens, decimal Entrada,
    FrequenciaParcelas Frequencia, int QuantidadeParcelas, DateOnly? PrimeiroVencimento, DateTime? CriadaEm,
    ModalidadeVenda Modalidade = ModalidadeVenda.Crediario, DateOnly? PrevisaoAcerto = null);

/// <summary>NomeProduto já traz a variação: "Jogo de cama (Azul · Casal)".</summary>
public record ItemResposta(Guid Id, Guid ProdutoId, Guid VariacaoId, string NomeProduto, string Variacao, int Quantidade,
    decimal PrecoUnitario, decimal Subtotal, int QuantidadeDevolvida);

public record PagamentoResposta(Guid Id, decimal Valor, FormaPagamento Forma, DateTime RecebidoEm, Guid RecebidoPorId, string? FotoReciboUrl);

public record ParcelaResposta(Guid Id, int Numero, DateOnly Vencimento, decimal Valor, decimal ValorPago, decimal Saldo,
    StatusParcela Status, bool Atrasada, int DiasDeAtraso, IReadOnlyList<PagamentoResposta> Pagamentos);

public record VendaResposta(Guid Id, Guid ClienteId, string ClienteNome, Guid VendedorId, DateTime CriadaEm,
    ModalidadeVenda Modalidade, DateOnly? PrevisaoAcerto,
    decimal Entrada, decimal Total, decimal ValorParcelado, decimal ValorPago, decimal Saldo,
    SituacaoVenda Situacao, IReadOnlyList<ItemResposta> Itens, IReadOnlyList<ParcelaResposta> Parcelas);

/// <summary>RN-12: a venda não é barrada por falta de estoque, mas o vendedor fica sabendo.</summary>
public record AvisoEstoque(Guid ProdutoId, Guid VariacaoId, string Nome, int Estoque);

public record VendaCriadaResposta(VendaResposta Venda, IReadOnlyList<AvisoEstoque> Avisos);

public record SimulacaoResposta(decimal Total, decimal Entrada, decimal ValorParcelado, IReadOnlyList<ItemResposta> Itens,
    IReadOnlyList<ParcelaResposta> Parcelas, IReadOnlyList<AvisoEstoque> Avisos);

public record PagamentoPedido(Guid? Id, decimal Valor, DateTime? RecebidoEm, string? FotoReciboUrl,
    FormaPagamento Forma = FormaPagamento.Dinheiro);

public record CobrancaResposta(Guid ParcelaId, Guid VendaId, Guid ClienteId, string ClienteNome, string Bairro, int Numero,
    int TotalParcelas, DateOnly Vencimento, decimal Valor, decimal Saldo, int DiasDeAtraso);

/// <summary>Seções 5 e 6: vendas, parcelas e pagamentos. O vendedor vende e cobra os clientes dele.</summary>
public static class VendasEndpoints
{
    /// <summary>Tolerância para o relógio do celular adiantado.</summary>
    private static readonly TimeSpan FolgaRelogio = TimeSpan.FromMinutes(10);

    public static void Mapear(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("").RequireAuthorization().WithTags("Vendas e cobrança");

        // Mostra total, parcelas e avisos de estoque antes de confirmar. Não grava nada.
        g.MapPost("/vendas/simulacao", async (VendaPedido pedido, UsuarioLogado eu, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            var preparo = await PrepararAsync(pedido, eu, db, relogio, ct);
            if (preparo.Erro is not null) return preparo.Erro;
            var venda = preparo.Venda!;
            var avisos = await AvisosAsync(db, venda, preparo.Produtos!, eu, jaGravada: false, ct);
            var resposta = Montar(venda, preparo.Cliente!.Nome, preparo.Produtos!, relogio.Hoje);
            return Results.Ok(new SimulacaoResposta(resposta.Total, resposta.Entrada, resposta.ValorParcelado,
                resposta.Itens, resposta.Parcelas, avisos));
        });

        // Abre uma nova venda: grava a venda, as parcelas e a saída do estoque juntas (RN-11).
        g.MapPost("/vendas", async (VendaPedido pedido, UsuarioLogado eu, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            // Reenvio do celular (sincronização): a venda já foi gravada, devolve a mesma.
            if (pedido.Id is { } id && await db.Vendas.AnyAsync(v => v.Id == id, ct))
            {
                var existente = await Consultas.VendasVisiveis(Consultas.VendasCompletas(db), db, eu).FirstOrDefaultAsync(v => v.Id == id, ct);
                if (existente is null || existente.ClienteId != pedido.ClienteId)
                    return Results.Problem(title: "Já existe outra venda com este Id.", statusCode: StatusCodes.Status409Conflict);
                return Results.Ok(new VendaCriadaResposta(await MontarAsync(db, existente, relogio.Hoje, ct), []));
            }

            var preparo = await PrepararAsync(pedido, eu, db, relogio, ct);
            if (preparo.Erro is not null) return preparo.Erro;
            var venda = preparo.Venda!;

            db.Vendas.Add(venda);
            // Sai do estoque de quem vendeu: o do vendedor, ou o depósito quando é o dono (RN-11).
            db.MovimentosEstoque.AddRange(venda.GerarSaidasDeEstoque(await Locais.DeQuemVendeAsync(db, eu, ct)));
            await db.SaveChangesAsync(ct);

            var avisos = await AvisosAsync(db, venda, preparo.Produtos!, eu, jaGravada: true, ct);
            return Results.Created($"/vendas/{venda.Id}",
                new VendaCriadaResposta(Montar(venda, preparo.Cliente!.Nome, preparo.Produtos!, relogio.Hoje), avisos));
        });

        g.MapGet("/vendas", async (UsuarioLogado eu, CobrancaDbContext db, Relogio relogio, CancellationToken ct,
            Guid? clienteId, Guid? vendedorId, SituacaoVenda? situacao) =>
        {
            var consulta = Consultas.VendasVisiveis(Consultas.VendasCompletas(db), db, eu).AsNoTracking();
            if (clienteId is not null) consulta = consulta.Where(v => v.ClienteId == clienteId);
            if (eu.EhDono && vendedorId is not null) consulta = consulta.Where(v => v.VendedorId == vendedorId);

            var vendas = await consulta.OrderByDescending(v => v.CriadaEm).ToListAsync(ct);
            if (situacao is not null) vendas = vendas.Where(v => v.Situacao == situacao).ToList();
            return Results.Ok(await MontarAsync(db, vendas, relogio.Hoje, ct));
        });

        g.MapGet("/vendas/{id:guid}", async (Guid id, UsuarioLogado eu, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            var venda = await Consultas.VendasVisiveis(Consultas.VendasCompletas(db), db, eu).AsNoTracking().FirstOrDefaultAsync(v => v.Id == id, ct);
            return venda is null ? Respostas.NaoEncontrado("Venda") : Results.Ok(await MontarAsync(db, venda, relogio.Hoje, ct));
        });

        // Parcelas a cobrar até a data (padrão: hoje), das mais atrasadas para as mais novas (RN-28).
        g.MapGet("/cobrancas", async (UsuarioLogado eu, CobrancaDbContext db, Relogio relogio, CancellationToken ct, DateOnly? ate) =>
        {
            var hoje = relogio.Hoje;
            var limite = ate ?? hoje;
            var vendas = await Consultas.VendasVisiveis(db.Vendas, db, eu)
                .Where(v => v.Parcelas.Any(p => p.Vencimento <= limite))
                .Include(v => v.Parcelas).ThenInclude(p => p.Pagamentos)
                .AsSplitQuery().AsNoTracking().ToListAsync(ct);
            var clienteIds = vendas.Select(v => v.ClienteId).Distinct().ToList();
            var clientes = await db.Clientes.AsNoTracking().Where(c => clienteIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);

            var cobrancas = vendas
                .SelectMany(v => v.Parcelas.Where(p => p.Vencimento <= limite && p.Saldo > 0).Select(p => (v, p)))
                .OrderBy(x => x.p.Vencimento).ThenBy(x => clientes[x.v.ClienteId].Nome)
                .Select(x => new CobrancaResposta(x.p.Id, x.v.Id, x.v.ClienteId, clientes[x.v.ClienteId].Nome,
                    clientes[x.v.ClienteId].Endereco.Bairro, x.p.Numero, x.v.Parcelas.Count, x.p.Vencimento,
                    x.p.Valor, x.p.Saldo, x.p.DiasDeAtraso(hoje)));
            return Results.Ok(cobrancas);
        });

        // RN-25/RN-26: recebe um pagamento (total ou parcial) de uma parcela.
        g.MapPost("/parcelas/{parcelaId:guid}/pagamentos", async (Guid parcelaId, PagamentoPedido pedido, UsuarioLogado eu,
            CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            var venda = await Consultas.VendasVisiveis(Consultas.VendasCompletas(db), db, eu)
                .FirstOrDefaultAsync(v => v.Parcelas.Any(p => p.Id == parcelaId), ct);
            if (venda is null) return Respostas.NaoEncontrado("Parcela");
            var parcela = venda.Parcelas.First(p => p.Id == parcelaId);

            // Reenvio do celular: o pagamento já está lá.
            if (pedido.Id is { } id && parcela.Pagamentos.Any(p => p.Id == id))
                return Results.Ok(await MontarAsync(db, venda, relogio.Hoje, ct));

            var agora = relogio.Agora;
            var recebidoEm = pedido.RecebidoEm?.ToUniversalTime() ?? agora;
            if (recebidoEm > agora + FolgaRelogio) return Respostas.Regra("RN-25", "A data do pagamento está no futuro.");

            var pagamento = parcela.RegistrarPagamento(pedido.Id ?? Guid.CreateVersion7(), pedido.Valor, pedido.Forma, recebidoEm, eu.Id, pedido.FotoReciboUrl);
            db.Pagamentos.Add(pagamento);
            await db.SaveChangesAsync(ct);
            return Results.Ok(await MontarAsync(db, venda, relogio.Hoje, ct));
        });
    }

    // ---------------------------------------------------------------- Montagem da venda

    private record Preparo(IResult? Erro, Venda? Venda = null, Cliente? Cliente = null, Dictionary<Guid, Produto>? Produtos = null);

    private static async Task<Preparo> PrepararAsync(VendaPedido pedido, UsuarioLogado eu, CobrancaDbContext db, Relogio relogio, CancellationToken ct)
    {
        if (pedido.Itens is not { Count: > 0 }) return new(Respostas.Regra("RN-17", "Uma venda tem pelo menos 1 item."));

        var cliente = await Consultas.ClientesVisiveis(db, eu).FirstOrDefaultAsync(c => c.Id == pedido.ClienteId, ct);
        if (cliente is null) return new(Respostas.NaoEncontrado("Cliente"));

        var ids = pedido.Itens.Select(i => i.ProdutoId).Distinct().ToList();
        var produtos = await db.Produtos.Include(p => p.Variacoes).Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var faltando = ids.FirstOrDefault(id => !produtos.ContainsKey(id));
        if (faltando != Guid.Empty) return new(Respostas.NaoEncontrado($"Produto {faltando}"));

        var agora = relogio.Agora;
        var criadaEm = pedido.CriadaEm?.ToUniversalTime() ?? agora;
        if (criadaEm > agora + FolgaRelogio) return new(Respostas.Regra("RN-40", "A data da venda está no futuro."));

        var diaDaVenda = DateOnly.FromDateTime(criadaEm);
        var primeiroVencimento = pedido.PrimeiroVencimento ?? pedido.Frequencia switch
        {
            FrequenciaParcelas.Semanal => relogio.Hoje.AddDays(7),
            FrequenciaParcelas.Quinzenal => relogio.Hoje.AddDays(15),
            _ => relogio.Hoje.AddMonths(1),
        };
        if (primeiroVencimento < diaDaVenda.AddDays(-1)) // -1: fuso de Brasília x UTC
            return new(Respostas.Regra("RN-23", "A 1ª parcela não pode vencer antes do dia da venda."));

        // A variação escolhida (cor/tamanho); sem ela, só vale produto de variação única.
        var itens = new List<ItemNovo>();
        foreach (var i in pedido.Itens)
        {
            var produto = produtos[i.ProdutoId];
            if (i.VariacaoId is { } vid)
            {
                var variacao = produto.Variacoes.FirstOrDefault(v => v.Id == vid);
                if (variacao is null) return new(Respostas.NaoEncontrado($"Variação {vid} do produto {produto.Nome}"));
                itens.Add(new ItemNovo(variacao, i.Quantidade));
            }
            else itens.Add(new ItemNovo(produto.VariacaoUnica, i.Quantidade));
        }

        var situacao = await Consultas.SituacaoDaLojaAsync(db, eu.LojaId, relogio.Hoje, ct);

        // O vendedor da venda é o do cliente: é ele quem vai cobrar (RN-16). Para o vendedor logado, é ele mesmo.
        var id = pedido.Id ?? Guid.CreateVersion7();
        var venda = pedido.Modalidade == ModalidadeVenda.Consignado
            ? Venda.CriarConsignado(id, situacao, cliente, cliente.VendedorId, criadaEm, itens,
                pedido.PrevisaoAcerto ?? throw new RegraDeNegocioException("RN-20", "Informe a data do acerto do consignado."))
            : Venda.Criar(id, situacao, cliente, cliente.VendedorId, criadaEm, itens,
                pedido.Entrada, pedido.Frequencia, pedido.QuantidadeParcelas, primeiroVencimento);
        return new(null, venda, cliente, produtos);
    }

    /// <summary>RN-12: avisa o que vai ficar negativo no estoque de quem está vendendo.</summary>
    private static async Task<List<AvisoEstoque>> AvisosAsync(CobrancaDbContext db, Venda venda, Dictionary<Guid, Produto> produtos,
        UsuarioLogado eu, bool jaGravada, CancellationToken ct)
    {
        var porVariacao = PorVariacao(produtos.Values);
        var local = await Locais.DeQuemVendeAsync(db, eu, ct);
        var saldos = await Locais.SaldosNoLocalAsync(db, local.Id, venda.Itens.Select(i => i.VariacaoId).Distinct().ToList(), ct);
        return venda.Itens
            .Select(i => (i, depois: saldos.GetValueOrDefault(i.VariacaoId) - (jaGravada ? 0 : i.Quantidade)))
            .Where(x => x.depois < 0)
            .Select(x => new AvisoEstoque(porVariacao[x.i.VariacaoId].ProdutoId, x.i.VariacaoId, porVariacao[x.i.VariacaoId].NomeCompleto, x.depois))
            .ToList();
    }

    private static Dictionary<Guid, Variacao> PorVariacao(IEnumerable<Produto> produtos) =>
        produtos.SelectMany(p => p.Variacoes).ToDictionary(v => v.Id);

    private static async Task<VendaResposta> MontarAsync(CobrancaDbContext db, Venda venda, DateOnly hoje, CancellationToken ct) =>
        (await MontarAsync(db, [venda], hoje, ct))[0];

    private static async Task<List<VendaResposta>> MontarAsync(CobrancaDbContext db, IReadOnlyList<Venda> vendas, DateOnly hoje, CancellationToken ct)
    {
        var variacaoIds = vendas.SelectMany(v => v.Itens).Select(i => i.VariacaoId).Distinct().ToList();
        var clienteIds = vendas.Select(v => v.ClienteId).Distinct().ToList();
        var produtos = await db.Produtos.AsNoTracking().Include(p => p.Variacoes)
            .Where(p => p.Variacoes.Any(v => variacaoIds.Contains(v.Id))).ToDictionaryAsync(p => p.Id, ct);
        var clientes = await db.Clientes.AsNoTracking().Where(c => clienteIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Nome, ct);
        return vendas.Select(v => Montar(v, clientes.GetValueOrDefault(v.ClienteId, ""), produtos, hoje)).ToList();
    }

    private static VendaResposta Montar(Venda v, string clienteNome, IReadOnlyDictionary<Guid, Produto> produtos, DateOnly hoje)
    {
        var porVariacao = PorVariacao(produtos.Values);
        var parcelas = v.Parcelas.OrderBy(p => p.Numero).Select(p => new ParcelaResposta(p.Id, p.Numero, p.Vencimento, p.Valor,
            p.ValorPago, p.Saldo, p.Status, p.EstaAtrasada(hoje), p.DiasDeAtraso(hoje),
            p.Pagamentos.OrderBy(x => x.RecebidoEm)
                .Select(x => new PagamentoResposta(x.Id, x.Valor, x.Forma, x.RecebidoEm, x.RecebidoPorId, x.FotoReciboUrl)).ToList())).ToList();
        var itens = v.Itens.Select(i =>
        {
            var variacao = porVariacao.GetValueOrDefault(i.VariacaoId);
            // "Jogo de cama (Azul · Casal)", ou só o nome quando o produto não varia.
            return new ItemResposta(i.Id, variacao?.ProdutoId ?? Guid.Empty, i.VariacaoId, variacao?.NomeCompleto ?? "",
                variacao?.Descricao ?? "", i.Quantidade, i.PrecoUnitario, i.Subtotal, i.QuantidadeDevolvida);
        }).ToList();
        var pago = parcelas.Sum(p => p.ValorPago);
        return new VendaResposta(v.Id, v.ClienteId, clienteNome, v.VendedorId, v.CriadaEm, v.Modalidade, v.PrevisaoAcerto, v.Entrada,
            v.Total, v.ValorParcelado, pago, v.ValorParcelado - pago, v.Situacao, itens, parcelas);
    }
}
