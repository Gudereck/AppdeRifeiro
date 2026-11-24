using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Catalogo;

public record LocalDto(Guid Id, string Nome, TipoLocalEstoque Tipo, Guid? ResponsavelId, bool Ativo);
public record SaldoDto(Guid ProdutoId, string Produto, Guid LocalId, string Local, int Saldo);
public record MovimentoDto(Guid Id, DateTime CriadoEm, Guid ProdutoId, Guid LocalId, TipoMovimentoEstoque Tipo, int Quantidade, Guid UsuarioId,
    Guid? ItemVendaId, Guid? AcertoId, Guid? OcorrenciaId, Guid? TransferenciaId);

public record PedidoEntrada(Guid ProdutoId, Guid? LocalId, int Quantidade);
public record PedidoAjuste(Guid ProdutoId, Guid LocalId, int QuantidadeContada);
public record ItemTransferencia(Guid ProdutoId, int Quantidade);
public record PedidoTransferencia(Guid OrigemId, Guid DestinoId, List<ItemTransferencia>? Itens);
public record PedidoAvaria(Guid ProdutoId, Guid? LocalId, int Quantidade);

/// <summary>Estoque por local (depósito, carro de cada vendedor, avariados). Saldo = soma dos movimentos.</summary>
public static class EndpointsEstoque
{
    public static void MapEstoque(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/estoque").WithTags("Estoque");
        g.MapGet("/locais", Locais_);
        g.MapGet("/saldos", Saldos);
        g.MapGet("/movimentos", Movimentos).RequireAuthorization(Politicas.Dono);
        g.MapPost("/entradas", Entrada).RequireAuthorization(Politicas.Dono);
        g.MapPost("/ajustes", Ajuste).RequireAuthorization(Politicas.Dono);
        g.MapPost("/transferencias", Transferir).RequireAuthorization(Politicas.Dono);
        g.MapPost("/avarias", Avaria);
    }

    private static async Task<IResult> Locais_(Sessao eu, CobrancaDbContext db)
    {
        // Garante que depósito e avariados existem, para o dono já poder dar entrada.
        await Locais.Deposito(db, eu.LojaId);
        await Locais.Avariados(db, eu.LojaId);
        if (db.ChangeTracker.HasChanges()) await db.SaveChangesAsync();
        return Results.Ok(await db.LocaisEstoque.AsNoTracking().OrderBy(l => l.Tipo).ThenBy(l => l.Nome)
            .Select(l => new LocalDto(l.Id, l.Nome, l.Tipo, l.ResponsavelId, l.Ativo)).ToListAsync());
    }

    /// <summary>Saldo de cada produto em cada local (só os que têm movimento). Filtra por local ou produto.</summary>
    private static async Task<IResult> Saldos(Guid? localId, Guid? produtoId, CobrancaDbContext db)
    {
        var q = db.MovimentosEstoque.AsQueryable();
        if (localId is { } l) q = q.Where(m => m.LocalId == l);
        if (produtoId is { } p) q = q.Where(m => m.ProdutoId == p);
        var saldos = await q.GroupBy(m => new { m.ProdutoId, m.LocalId })
            .Select(g => new { g.Key.ProdutoId, g.Key.LocalId, Saldo = g.Sum(m => m.Quantidade) }).ToListAsync();
        var produtos = await db.Produtos.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nome);
        var locais = await db.LocaisEstoque.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nome);
        return Results.Ok(saldos.Where(s => produtos.ContainsKey(s.ProdutoId) && locais.ContainsKey(s.LocalId))
            .Select(s => new SaldoDto(s.ProdutoId, produtos[s.ProdutoId], s.LocalId, locais[s.LocalId], s.Saldo))
            .OrderBy(s => s.Produto).ThenBy(s => s.Local));
    }

    /// <summary>Histórico de onde cada unidade foi parar (mais recentes primeiro, até 500).</summary>
    private static async Task<IResult> Movimentos(Guid? produtoId, Guid? localId, int? limite, CobrancaDbContext db)
    {
        var q = db.MovimentosEstoque.AsNoTracking();
        if (produtoId is { } p) q = q.Where(m => m.ProdutoId == p);
        if (localId is { } l) q = q.Where(m => m.LocalId == l);
        return Results.Ok(await q.OrderByDescending(m => m.CriadoEm).Take(Math.Clamp(limite ?? 200, 1, 500))
            .Select(m => new MovimentoDto(m.Id, m.CriadoEm, m.ProdutoId, m.LocalId, m.Tipo, m.Quantidade, m.UsuarioId,
                m.ItemVendaId, m.AcertoId, m.OcorrenciaId, m.TransferenciaId)).ToListAsync());
    }

    /// <summary>Mercadoria chegando. Sem local, entra no depósito.</summary>
    private static async Task<IResult> Entrada(PedidoEntrada p, Sessao eu, CobrancaDbContext db)
    {
        var produto = await db.Produtos.FirstOrDefaultAsync(x => x.Id == p.ProdutoId);
        if (produto is null) return Erro.NaoEncontrado("Produto");
        var local = p.LocalId is { } id ? await db.LocaisEstoque.FirstOrDefaultAsync(l => l.Id == id) : await Locais.Deposito(db, eu.LojaId);
        if (local is null) return Erro.NaoEncontrado("Local");
        db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(produto, local, p.Quantidade, eu.UsuarioId));
        await db.SaveChangesAsync();
        return Results.Ok(await SaldoNoLocal(db, produto, local));
    }

    /// <summary>Depois de contar: informa quanto tem de fato; a diferença vira um movimento de ajuste.</summary>
    private static async Task<IResult> Ajuste(PedidoAjuste p, Sessao eu, CobrancaDbContext db)
    {
        if (p.QuantidadeContada < 0) return Erro.Regra("A quantidade contada não pode ser negativa.");
        var produto = await db.Produtos.FirstOrDefaultAsync(x => x.Id == p.ProdutoId);
        var local = await db.LocaisEstoque.FirstOrDefaultAsync(l => l.Id == p.LocalId);
        if (produto is null || local is null) return Erro.NaoEncontrado("Produto ou local");
        var atual = await db.MovimentosEstoque.Where(m => m.ProdutoId == produto.Id && m.LocalId == local.Id).SumAsync(m => m.Quantidade);
        if (p.QuantidadeContada != atual)
        {
            db.MovimentosEstoque.Add(MovimentoEstoque.Ajuste(produto, local, p.QuantidadeContada - atual, eu.UsuarioId));
            await db.SaveChangesAsync();
        }
        return Results.Ok(await SaldoNoLocal(db, produto, local));
    }

    /// <summary>Ex.: depósito → carro do vendedor. Um par de movimentos por produto, tudo numa gravação só.</summary>
    private static async Task<IResult> Transferir(PedidoTransferencia p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        if (p.Itens is not { Count: > 0 }) return Erro.Regra("Informe os produtos a transferir.");
        var origem = await db.LocaisEstoque.FirstOrDefaultAsync(l => l.Id == p.OrigemId);
        var destino = await db.LocaisEstoque.FirstOrDefaultAsync(l => l.Id == p.DestinoId);
        if (origem is null || destino is null) return Erro.NaoEncontrado("Local");
        var ids = p.Itens.Select(i => i.ProdutoId).ToList();
        var produtos = await db.Produtos.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id);
        if (produtos.Count != ids.Distinct().Count()) return Erro.NaoEncontrado("Produto");

        var transferencia = new Transferencia(origem, destino, relogio.GetUtcNow().UtcDateTime, eu.UsuarioId);
        db.Transferencias.Add(transferencia);
        foreach (var item in p.Itens)
        {
            var (saida, entrada) = transferencia.Mover(produtos[item.ProdutoId], item.Quantidade);
            db.MovimentosEstoque.AddRange(saida, entrada);
        }
        await db.SaveChangesAsync();
        return Results.Ok(new { transferencia.Id });
    }

    /// <summary>RN-48: unidades com defeito vão para os avariados. O vendedor só registra no próprio estoque.</summary>
    private static async Task<IResult> Avaria(PedidoAvaria p, Sessao eu, CobrancaDbContext db)
    {
        var produto = await db.Produtos.FirstOrDefaultAsync(x => x.Id == p.ProdutoId);
        if (produto is null) return Erro.NaoEncontrado("Produto");
        LocalEstoque? origem;
        if (eu.EhVendedor)
        {
            var vendedor = await db.Usuarios.FirstAsync(u => u.Id == eu.UsuarioId);
            origem = await Locais.DoVendedor(db, vendedor);
            if (p.LocalId is { } pedido && pedido != origem.Id) return Erro.Proibido("Você só registra avaria no seu próprio estoque.");
        }
        else origem = p.LocalId is { } id ? await db.LocaisEstoque.FirstOrDefaultAsync(l => l.Id == id) : await Locais.Deposito(db, eu.LojaId);
        if (origem is null) return Erro.NaoEncontrado("Local");

        var (saida, entrada) = MovimentoEstoque.Avaria(produto, origem, await Locais.Avariados(db, eu.LojaId), p.Quantidade, eu.UsuarioId);
        db.MovimentosEstoque.AddRange(saida, entrada);
        await db.SaveChangesAsync();
        return Results.Ok(await SaldoNoLocal(db, produto, origem));
    }

    private static async Task<SaldoDto> SaldoNoLocal(CobrancaDbContext db, Produto produto, LocalEstoque local) =>
        new(produto.Id, produto.Nome, local.Id, local.Nome,
            await db.MovimentosEstoque.Where(m => m.ProdutoId == produto.Id && m.LocalId == local.Id).SumAsync(m => m.Quantidade));
}
