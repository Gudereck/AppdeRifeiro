using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Api.Fotos;
using Cobranca.Api.Vendas;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Cobranca;

/// <summary>Filtro da lista de cobranças. AReceber = saldo em aberto e não dada como perda.</summary>
public enum FiltroParcelas { AReceber, Atrasadas, VenceHoje, Pagas, Perdidas, Todas }

public record ClienteResumo(Guid Id, string Nome, string Telefone, string Bairro, double? Latitude, double? Longitude);
public record PessoaResumo(Guid Id, string Nome);
public record VendaResumo(Guid Id, ModalidadeVenda Modalidade, int TotalParcelas);
public record CobrancaDto(ParcelaDto Parcela, ClienteResumo Cliente, PessoaResumo Vendedor, VendaResumo Venda);

/// <summary>FotoReciboUrl: endereço devolvido pelo POST /fotos/recibos (opcional).</summary>
public record PedidoPagamento(Guid? Id, decimal Valor, FormaPagamento Forma, DateTimeOffset? RecebidoEm, string? FotoReciboUrl);
public record PedidoDesconto(decimal Valor, string? Motivo);
public record ResultadoCobranca(ParcelaDto Parcela, SituacaoVenda SituacaoVenda);

public record ResumoPainel(decimal Atrasado, int ParcelasAtrasadas, decimal VenceHoje, int ParcelasVencendoHoje,
    decimal FaltaReceber, int ParcelasEmAberto, decimal JaRecebido, decimal TotalVendido, decimal Perdido,
    int ConsignadosAguardandoAcerto, int AcertosAtrasados);

/// <summary>Seção 6: parcelas, pagamentos e atraso (RN-25 a RN-28).</summary>
public static class EndpointsCobranca
{
    public static void MapCobranca(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/parcelas").WithTags("Cobrança");
        g.MapGet("", Listar);
        g.MapPost("/{id:guid}/pagamentos", Receber);
        g.MapPost("/{id:guid}/descontos", Descontar);
        g.MapPost("/{id:guid}/perda", RegistrarPerda);
        g.MapDelete("/{id:guid}/perda", DesfazerPerda).RequireAuthorization(Politicas.Dono);

        app.MapGet("/painel", Painel).WithTags("Cobrança");
    }

    /// <summary>
    /// Lista de cobranças, mais atrasadas primeiro. O vendedor vê só as dos próprios clientes (RN-16);
    /// o dono pode filtrar por vendedor (quem atende o cliente hoje).
    /// </summary>
    private static async Task<IResult> Listar(FiltroParcelas? situacao, Guid? clienteId, Guid? vendedorId, Guid? vendaId,
        Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var hoje = relogio.Hoje();
        var clientes = db.ClientesVisiveis(eu).AsNoTracking();
        if (eu.EhDono && vendedorId is { } vd) clientes = clientes.Where(c => c.VendedorId == vd);
        if (clienteId is { } c) clientes = clientes.Where(x => x.Id == c);
        var clientesPorId = await clientes.ToDictionaryAsync(x => x.Id);

        var ids = clientesPorId.Keys.ToList();
        var vendasQ = db.Vendas.AsNoTracking().Where(v => ids.Contains(v.ClienteId));
        if (vendaId is { } v) vendasQ = vendasQ.Where(x => x.Id == v);
        var vendas = await vendasQ.Select(x => new { x.Id, x.ClienteId, x.Modalidade, Total = x.Parcelas.Count }).ToDictionaryAsync(x => x.Id);
        var vendaIds = vendas.Keys.ToList();
        var parcelas = await db.ParcelasComValores().AsNoTracking().Where(p => vendaIds.Contains(p.VendaId)).ToListAsync();
        var nomes = await db.NomesDeUsuarios();

        var filtradas = (situacao ?? FiltroParcelas.AReceber) switch
        {
            FiltroParcelas.AReceber => parcelas.Where(p => p.Saldo > 0 && !p.Perdida),
            FiltroParcelas.Atrasadas => parcelas.Where(p => p.EstaAtrasada(hoje)),
            FiltroParcelas.VenceHoje => parcelas.Where(p => p.Vencimento == hoje && p.Saldo > 0 && !p.Perdida),
            FiltroParcelas.Pagas => parcelas.Where(p => p.Status == StatusParcela.Paga),
            FiltroParcelas.Perdidas => parcelas.Where(p => p.Perdida),
            _ => parcelas,
        };

        return Results.Ok(filtradas.OrderByDescending(p => p.DiasDeAtraso(hoje)).ThenBy(p => p.Vencimento).Select(p =>
        {
            var venda = vendas[p.VendaId];
            var cliente = clientesPorId[venda.ClienteId];
            return new CobrancaDto(Mapeamento.Dto(p, hoje),
                new ClienteResumo(cliente.Id, cliente.Nome, cliente.Telefone, cliente.Endereco.Bairro, cliente.Latitude, cliente.Longitude),
                new PessoaResumo(cliente.VendedorId, nomes.GetValueOrDefault(cliente.VendedorId, "")),
                new VendaResumo(venda.Id, venda.Modalidade, venda.Total));
        }));
    }

    /// <summary>
    /// RN-25 e RN-26: recebe até o saldo da parcela. Pagamento dividido em formas diferentes = um pedido por forma.
    /// O id pode vir do celular (RN-40): reenviar o mesmo pagamento não cobra duas vezes.
    /// </summary>
    private static async Task<IResult> Receber(Guid id, PedidoPagamento p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        if (p.Id is { } pagamentoId && await db.Pagamentos.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(x => x.Id == pagamentoId) is { } ja)
            return ja.ParcelaId == id && ja.LojaId == eu.LojaId
                ? Results.Ok(await Resultado(db, eu, id, relogio))
                : Erro.Conflito("Já existe um pagamento com este id.");

        if (await ParcelaVisivel(db, eu, id) is not { } parcela) return Erro.NaoEncontrado("Parcela");
        var recebidoEm = relogio.Quando(p.RecebidoEm);
        await Lancamentos.ExigirPeriodoAberto(db, eu.UsuarioId, Relogio.DataLocal(recebidoEm));

        db.Novos(parcela.RegistrarPagamento(p.Id ?? Guid.CreateVersion7(), p.Valor, p.Forma, recebidoEm, eu.UsuarioId,
            EnderecoFoto.Conferir(p.FotoReciboUrl, eu.LojaId, TipoFoto.Recibos)));
        db.TravarVersao(parcela);
        await db.SaveChangesAsync();
        return Results.Ok(await Resultado(db, eu, id, relogio));
    }

    /// <summary>Abatimento negociado na cobrança (não é dinheiro recebido).</summary>
    private static async Task<IResult> Descontar(Guid id, PedidoDesconto p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        if (string.IsNullOrWhiteSpace(p.Motivo)) return Erro.Regra("Informe o motivo do desconto.");
        if (await ParcelaVisivel(db, eu, id) is not { } parcela) return Erro.NaoEncontrado("Parcela");
        var agora = relogio.GetUtcNow().UtcDateTime;
        await Lancamentos.ExigirPeriodoAberto(db, eu.UsuarioId, Relogio.DataLocal(agora));
        db.Novos(parcela.ConcederDesconto(p.Valor, p.Motivo, agora, eu.UsuarioId));
        db.TravarVersao(parcela);
        await db.SaveChangesAsync();
        return Results.Ok(await Resultado(db, eu, id, relogio));
    }

    /// <summary>Dá a dívida como perdida ("mamão"): sai da rota e da cobrança.</summary>
    private static async Task<IResult> RegistrarPerda(Guid id, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        if (await ParcelaVisivel(db, eu, id) is not { } parcela) return Erro.NaoEncontrado("Parcela");
        parcela.RegistrarPerda(relogio.GetUtcNow().UtcDateTime, eu.UsuarioId);
        await db.SaveChangesAsync();
        return Results.Ok(await Resultado(db, eu, id, relogio));
    }

    /// <summary>Só o dono desfaz a perda: a dívida volta para a cobrança.</summary>
    private static async Task<IResult> DesfazerPerda(Guid id, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        if (await ParcelaVisivel(db, eu, id) is not { } parcela) return Erro.NaoEncontrado("Parcela");
        parcela.DesfazerPerda();
        await db.SaveChangesAsync();
        return Results.Ok(await Resultado(db, eu, id, relogio));
    }

    /// <summary>Números do topo do painel. Para o vendedor, só da carteira dele.</summary>
    private static async Task<IResult> Painel(Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var hoje = relogio.Hoje();
        var vendas = await db.VendasVisiveis(eu).AsNoTracking().Completas().ToListAsync();
        var parcelas = vendas.SelectMany(v => v.Parcelas).ToList();
        var abertas = parcelas.Where(p => p.Saldo > 0 && !p.Perdida).ToList();
        var atrasadas = abertas.Where(p => p.EstaAtrasada(hoje)).ToList();
        var deHoje = abertas.Where(p => p.Vencimento == hoje).ToList();
        var aguardando = vendas.Where(v => v.Situacao == SituacaoVenda.AguardandoAcerto).ToList();

        return Results.Ok(new ResumoPainel(
            atrasadas.Sum(p => p.Saldo), atrasadas.Count, deHoje.Sum(p => p.Saldo), deHoje.Count,
            abertas.Sum(p => p.Saldo), abertas.Count,
            parcelas.Sum(p => p.ValorPago) + vendas.Sum(v => v.Entrada),
            vendas.Where(v => v.Situacao != SituacaoVenda.AguardandoAcerto).Sum(v => v.Total),
            parcelas.Where(p => p.Perdida).Sum(p => p.Saldo),
            aguardando.Count, aguardando.Count(v => v.PrevisaoAcerto < hoje)));
    }

    /// <summary>Parcela (rastreada, com pagamentos e descontos) de um cliente que a pessoa atende. Senão, null (404).</summary>
    private static async Task<Parcela?> ParcelaVisivel(CobrancaDbContext db, Sessao eu, Guid id)
    {
        var parcela = await db.ParcelasComValores().FirstOrDefaultAsync(p => p.Id == id);
        if (parcela is null) return null;
        return await db.VendasVisiveis(eu).AnyAsync(v => v.Id == parcela.VendaId) ? parcela : null;
    }

    private static async Task<ResultadoCobranca> Resultado(CobrancaDbContext db, Sessao eu, Guid parcelaId, TimeProvider relogio)
    {
        var parcela = await db.ParcelasComValores().AsNoTracking().FirstAsync(p => p.Id == parcelaId);
        var venda = await db.Vendas.AsNoTracking().Completas().FirstAsync(v => v.Id == parcela.VendaId);
        return new ResultadoCobranca(Mapeamento.Dto(parcela, relogio.Hoje()), venda.Situacao);
    }
}
