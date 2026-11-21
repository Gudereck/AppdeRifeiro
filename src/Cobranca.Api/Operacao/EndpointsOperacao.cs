using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Api.Fotos;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Operacao;

public record ParadaPedido(Guid ClienteId, TimeOnly ChegadaPrevista);
public record PedidoRota(Guid? VendedorId, DateOnly Data, decimal DistanciaKm, List<ParadaPedido>? Paradas);
public record ParadaDto(Guid Id, Guid ClienteId, string ClienteNome, int Ordem, TimeOnly ChegadaPrevista);
public record RotaDto(Guid Id, Guid VendedorId, DateOnly Data, DateTime GeradaEm, decimal DistanciaKm, List<ParadaDto> Paradas);

public record PedidoVisita(Guid ClienteId, ResultadoVisita Resultado, double? Latitude, double? Longitude, string? Observacao,
    DateOnly? VoltarEm, Guid? ParadaRotaId, DateTimeOffset? RealizadaEm);
public record VisitaDto(Guid Id, Guid VendedorId, Guid ClienteId, Guid? ParadaRotaId, DateTime RealizadaEm, double? Latitude, double? Longitude,
    ResultadoVisita Resultado, string? Observacao, DateOnly? VoltarEm);

public record PedidoLembrete(DateTimeOffset Quando, string? Texto, Guid? ClienteId, Guid? ParcelaId);
public record LembreteDto(Guid Id, Guid UsuarioId, Guid? ClienteId, Guid? ParcelaId, DateTime Quando, string Texto, DateTime? ConcluidoEm);

public record CategoriaDespesaDto(Guid Id, string Nome);
public record NovaCategoriaDespesa(string? Nome);
/// <summary>FotoComprovanteUrl: endereço devolvido pelo POST /fotos/despesas (opcional).</summary>
public record PedidoDespesa(Guid CategoriaId, decimal Valor, DateOnly Data, string? Descricao, string? FotoComprovanteUrl);
public record DespesaDto(Guid Id, Guid UsuarioId, Guid CategoriaId, string Categoria, decimal Valor, DateOnly Data, string? Descricao, string? FotoComprovanteUrl);

public record PedidoFechamento(Guid VendedorId, DateOnly Inicio, DateOnly Fim);
public record FechamentoDto(Guid Id, Guid VendedorId, DateOnly Inicio, DateOnly Fim, DateTime FechadoEm, Guid FechadoPorId);
/// <summary>Conferência do período: tudo calculado dos lançamentos (nada é gravado no fechamento).</summary>
public record ResumoPeriodo(Guid VendedorId, string VendedorNome, DateOnly Inicio, DateOnly Fim,
    int VendasCrediario, decimal ValorVendido, decimal Entradas, int ConsignadosDeixados, int Acertos, decimal ValorAcertado,
    decimal Recebido, Dictionary<FormaPagamento, decimal> RecebidoPorForma, decimal Descontos, decimal Despesas,
    decimal Liquido, FechamentoDto? Fechamento);

/// <summary>Seção 7 (rota) e o dia a dia do vendedor: visitas, agenda, despesas e o fechamento feito pelo dono.</summary>
public static class EndpointsOperacao
{
    private static readonly string[] CategoriasPadrao = ["Combustível", "Alimentação", "Manutenção", "Outros"];

    public static void MapOperacao(this IEndpointRouteBuilder app)
    {
        var r = app.MapGroup("/rotas").WithTags("Rota");
        r.MapGet("", ObterRota);
        r.MapPost("", SalvarRota);

        var v = app.MapGroup("/visitas").WithTags("Visitas");
        v.MapGet("", ListarVisitas);
        v.MapPost("", RegistrarVisita);

        var l = app.MapGroup("/lembretes").WithTags("Agenda");
        l.MapGet("", ListarLembretes);
        l.MapPost("", CriarLembrete);
        l.MapPost("/{id:guid}/concluir", ConcluirLembrete);

        var d = app.MapGroup("/despesas").WithTags("Despesas");
        d.MapGet("/categorias", CategoriasDespesa);
        d.MapPost("/categorias", CriarCategoriaDespesa).RequireAuthorization(Politicas.Dono);
        d.MapGet("", ListarDespesas);
        d.MapPost("", RegistrarDespesa);

        var f = app.MapGroup("/fechamentos").WithTags("Fechamento");
        f.MapGet("", ListarFechamentos);
        f.MapGet("/previa", Previa).RequireAuthorization(Politicas.Dono);
        f.MapPost("", Fechar).RequireAuthorization(Politicas.Dono);
    }

    // ------------------------------------------------------------------ Rota (RN-33 a RN-39)

    /// <summary>A rota gravada de um dia (o cálculo da ordem é feito no aparelho, com o mapa).</summary>
    private static async Task<IResult> ObterRota(DateOnly? data, Guid? vendedorId, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var quem = eu.EhDono ? vendedorId ?? eu.UsuarioId : eu.UsuarioId;
        var dia = data ?? relogio.Hoje();
        var rota = await db.Rotas.AsNoTracking().Include(x => x.Paradas).FirstOrDefaultAsync(x => x.VendedorId == quem && x.Data == dia);
        return rota is null ? Erro.NaoEncontrado("Rota") : Results.Ok(await RotaDto(db, rota));
    }

    /// <summary>
    /// RN-38: uma rota por vendedor por dia; gravar de novo substitui a do dia.
    /// RN-15, RN-33, RN-34: só clientes do vendedor, com localização, cada um uma vez (conferido no domínio).
    /// </summary>
    private static async Task<IResult> SalvarRota(PedidoRota p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var quem = eu.EhDono ? p.VendedorId ?? eu.UsuarioId : eu.UsuarioId;
        var vendedor = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == quem && u.Ativo);
        if (vendedor is null) return Erro.Regra("Vendedor não encontrado ou desativado.");
        if (p.DistanciaKm < 0) return Erro.Regra("A distância não pode ser negativa.");
        var paradas = p.Paradas ?? [];
        var ids = paradas.Select(x => x.ClienteId).ToList();
        var clientes = await db.Clientes.Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id);
        if (clientes.Count != ids.Distinct().Count()) return Erro.Regra("Cliente da rota não encontrado.");

        var rota = new Rota(vendedor, p.Data, relogio.GetUtcNow().UtcDateTime, p.DistanciaKm);
        foreach (var parada in paradas) rota.AdicionarParada(clientes[parada.ClienteId], parada.ChegadaPrevista);

        await using var transacao = await db.Database.BeginTransactionAsync();
        var anterior = await db.Rotas.FirstOrDefaultAsync(x => x.VendedorId == quem && x.Data == p.Data);
        if (anterior is not null)
        {
            db.Rotas.Remove(anterior);
            await db.SaveChangesAsync(); // a antiga sai antes, por causa da regra de uma rota por dia
        }
        db.Rotas.Add(rota);
        await db.SaveChangesAsync();
        await transacao.CommitAsync();
        return Results.Ok(await RotaDto(db, rota));
    }

    private static async Task<RotaDto> RotaDto(CobrancaDbContext db, Rota rota)
    {
        var ids = rota.Paradas.Select(p => p.ClienteId).ToList();
        var nomes = await db.Clientes.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Nome);
        return new RotaDto(rota.Id, rota.VendedorId, rota.Data, rota.GeradaEm, rota.DistanciaKm,
            rota.Paradas.OrderBy(p => p.Ordem)
                .Select(p => new ParadaDto(p.Id, p.ClienteId, nomes.GetValueOrDefault(p.ClienteId, ""), p.Ordem, p.ChegadaPrevista)).ToList());
    }

    // ------------------------------------------------------------------ Visitas

    private static async Task<IResult> ListarVisitas(Guid? clienteId, Guid? vendedorId, DateOnly? de, DateOnly? ate, Sessao eu, CobrancaDbContext db)
    {
        var q = db.Visitas.AsNoTracking();
        if (!eu.EhDono) q = q.Where(x => x.VendedorId == eu.UsuarioId);
        else if (vendedorId is { } vd) q = q.Where(x => x.VendedorId == vd);
        if (clienteId is { } c) q = q.Where(x => x.ClienteId == c);
        if (de is { } d) { var inicio = Relogio.InicioDoDia(d); q = q.Where(x => x.RealizadaEm >= inicio); }
        if (ate is { } a) { var fim = Relogio.InicioDoDia(a.AddDays(1)); q = q.Where(x => x.RealizadaEm < fim); }
        return Results.Ok(await q.OrderByDescending(x => x.RealizadaEm).Take(500).Select(x => new VisitaDto(x.Id, x.VendedorId, x.ClienteId,
            x.ParadaRotaId, x.RealizadaEm, x.Latitude, x.Longitude, x.Resultado, x.Observacao, x.VoltarEm)).ToListAsync());
    }

    /// <summary>Check-in: prova que esteve no cliente, mesmo sem pagamento (ausente, pediu prazo, recusou).</summary>
    private static async Task<IResult> RegistrarVisita(PedidoVisita p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var cliente = await db.ClientesVisiveis(eu).FirstOrDefaultAsync(c => c.Id == p.ClienteId);
        if (cliente is null) return Erro.NaoEncontrado("Cliente");
        ParadaRota? parada = null;
        if (p.ParadaRotaId is { } pid)
        {
            parada = await db.ParadasRota.FirstOrDefaultAsync(x => x.Id == pid && x.ClienteId == cliente.Id);
            if (parada is null) return Erro.Regra("Parada da rota não encontrada para este cliente.");
        }
        var eu_ = await db.Usuarios.FirstAsync(u => u.Id == eu.UsuarioId);
        var visita = new Visita(eu_, cliente, relogio.Quando(p.RealizadaEm), p.Resultado, p.Latitude, p.Longitude, p.Observacao, p.VoltarEm, parada);
        db.Visitas.Add(visita);
        await db.SaveChangesAsync();
        return Results.Created($"/visitas/{visita.Id}", new VisitaDto(visita.Id, visita.VendedorId, visita.ClienteId, visita.ParadaRotaId,
            visita.RealizadaEm, visita.Latitude, visita.Longitude, visita.Resultado, visita.Observacao, visita.VoltarEm));
    }

    // ------------------------------------------------------------------ Agenda

    /// <summary>Sem "todos", só os pendentes. O dono pode ver a agenda de alguém da equipe.</summary>
    private static async Task<IResult> ListarLembretes(bool? todos, Guid? usuarioId, Sessao eu, CobrancaDbContext db)
    {
        var quem = eu.EhDono ? usuarioId ?? eu.UsuarioId : eu.UsuarioId;
        var q = db.Lembretes.AsNoTracking().Where(x => x.UsuarioId == quem);
        if (todos != true) q = q.Where(x => x.ConcluidoEm == null);
        return Results.Ok(await q.OrderBy(x => x.Quando).Take(500).Select(x => LembreteDto(x)).ToListAsync());
    }

    private static async Task<IResult> CriarLembrete(PedidoLembrete p, Sessao eu, CobrancaDbContext db)
    {
        Cliente? cliente = null;
        Parcela? parcela = null;
        if (p.ClienteId is { } cid && (cliente = await db.ClientesVisiveis(eu).FirstOrDefaultAsync(c => c.Id == cid)) is null)
            return Erro.NaoEncontrado("Cliente");
        if (p.ParcelaId is { } pid)
        {
            parcela = await db.Parcelas.FirstOrDefaultAsync(x => x.Id == pid);
            if (parcela is null || !await db.VendasVisiveis(eu).AnyAsync(v => v.Id == parcela.VendaId)) return Erro.NaoEncontrado("Parcela");
        }
        var usuario = await db.Usuarios.FirstAsync(u => u.Id == eu.UsuarioId);
        var lembrete = new Lembrete(usuario, p.Quando.UtcDateTime, p.Texto ?? "", cliente, parcela);
        db.Lembretes.Add(lembrete);
        await db.SaveChangesAsync();
        return Results.Created($"/lembretes/{lembrete.Id}", LembreteDto(lembrete));
    }

    private static async Task<IResult> ConcluirLembrete(Guid id, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var lembrete = await db.Lembretes.FirstOrDefaultAsync(x => x.Id == id && (eu.EhDono || x.UsuarioId == eu.UsuarioId));
        if (lembrete is null) return Erro.NaoEncontrado("Lembrete");
        lembrete.Concluir(relogio.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        return Results.Ok(LembreteDto(lembrete));
    }

    private static LembreteDto LembreteDto(Lembrete x) => new(x.Id, x.UsuarioId, x.ClienteId, x.ParcelaId, x.Quando, x.Texto, x.ConcluidoEm);

    // ------------------------------------------------------------------ Despesas

    /// <summary>Lojas novas recebem categorias padrão na primeira consulta.</summary>
    private static async Task<IResult> CategoriasDespesa(Sessao eu, CobrancaDbContext db)
    {
        if (!await db.CategoriasDespesa.AnyAsync())
        {
            db.CategoriasDespesa.AddRange(CategoriasPadrao.Select(n => new CategoriaDespesa(eu.LojaId, n)));
            await db.SaveChangesAsync();
        }
        return Results.Ok(await db.CategoriasDespesa.AsNoTracking().OrderBy(x => x.Nome).Select(x => new CategoriaDespesaDto(x.Id, x.Nome)).ToListAsync());
    }

    private static async Task<IResult> CriarCategoriaDespesa(NovaCategoriaDespesa n, Sessao eu, CobrancaDbContext db)
    {
        var nome = n.Nome?.Trim() ?? "";
        if (await db.CategoriasDespesa.AnyAsync(x => x.Nome == nome)) return Erro.Conflito("Já existe uma categoria com este nome.");
        var categoria = new CategoriaDespesa(eu.LojaId, nome);
        db.CategoriasDespesa.Add(categoria);
        await db.SaveChangesAsync();
        return Results.Created($"/despesas/categorias/{categoria.Id}", new CategoriaDespesaDto(categoria.Id, categoria.Nome));
    }

    private static async Task<IResult> ListarDespesas(Guid? usuarioId, DateOnly? de, DateOnly? ate, Sessao eu, CobrancaDbContext db)
    {
        var q = db.Despesas.AsNoTracking();
        if (!eu.EhDono) q = q.Where(x => x.UsuarioId == eu.UsuarioId);
        else if (usuarioId is { } u) q = q.Where(x => x.UsuarioId == u);
        if (de is { } d) q = q.Where(x => x.Data >= d);
        if (ate is { } a) q = q.Where(x => x.Data <= a);
        var categorias = await db.CategoriasDespesa.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.Nome);
        return Results.Ok((await q.OrderByDescending(x => x.Data).Take(1000).ToListAsync()).Select(x => DespesaDto(x, categorias)));
    }

    /// <summary>Gasto de quem está logado, descontado no fechamento do período.</summary>
    private static async Task<IResult> RegistrarDespesa(PedidoDespesa p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        if (p.Data > relogio.Hoje()) return Erro.Regra("A data da despesa não pode estar no futuro.");
        var categoria = await db.CategoriasDespesa.FirstOrDefaultAsync(x => x.Id == p.CategoriaId);
        if (categoria is null) return Erro.NaoEncontrado("Categoria");
        await Lancamentos.ExigirPeriodoAberto(db, eu.UsuarioId, p.Data);
        var usuario = await db.Usuarios.FirstAsync(u => u.Id == eu.UsuarioId);
        var despesa = new Despesa(usuario, categoria, p.Valor, p.Data, p.Descricao,
            EnderecoFoto.Conferir(p.FotoComprovanteUrl, eu.LojaId, TipoFoto.Despesas));
        db.Despesas.Add(despesa);
        await db.SaveChangesAsync();
        return Results.Created($"/despesas/{despesa.Id}", DespesaDto(despesa, new() { [categoria.Id] = categoria.Nome }));
    }

    private static DespesaDto DespesaDto(Despesa x, Dictionary<Guid, string> categorias) =>
        new(x.Id, x.UsuarioId, x.CategoriaId, categorias.GetValueOrDefault(x.CategoriaId, ""), x.Valor, x.Data, x.Descricao, x.FotoComprovanteUrl);

    // ------------------------------------------------------------------ Fechamento do período

    private static async Task<IResult> ListarFechamentos(Guid? vendedorId, Sessao eu, CobrancaDbContext db)
    {
        var quem = eu.EhDono ? vendedorId : eu.UsuarioId;
        var q = db.Fechamentos.AsNoTracking();
        if (quem is { } v) q = q.Where(x => x.VendedorId == v);
        return Results.Ok(await q.OrderByDescending(x => x.Fim).Select(x => FechamentoDto(x)).ToListAsync());
    }

    /// <summary>Conferência antes de fechar: vendas, acertos, recebimentos e despesas do vendedor no período.</summary>
    private static async Task<IResult> Previa(Guid vendedorId, DateOnly inicio, DateOnly fim, CobrancaDbContext db)
    {
        if (fim < inicio) return Erro.Regra("O fim do período deve ser depois do início.");
        var vendedor = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == vendedorId);
        return vendedor is null ? Erro.NaoEncontrado("Vendedor") : Results.Ok(await Resumo(db, vendedor, inicio, fim, null));
    }

    /// <summary>Depois de fechado, nada daquele período pode ser lançado para o vendedor.</summary>
    private static async Task<IResult> Fechar(PedidoFechamento p, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var vendedor = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == p.VendedorId);
        if (vendedor is null) return Erro.NaoEncontrado("Vendedor");
        if (p.Fim > relogio.Hoje()) return Erro.Regra("Não dá para fechar um período que ainda não terminou.");
        var anteriores = await db.Fechamentos.Where(x => x.VendedorId == vendedor.Id).ToListAsync();
        var fechamento = new Fechamento(vendedor, p.Inicio, p.Fim, relogio.GetUtcNow().UtcDateTime, eu.UsuarioId, anteriores);
        db.Fechamentos.Add(fechamento);
        await db.SaveChangesAsync();
        return Results.Created($"/fechamentos/{fechamento.Id}", await Resumo(db, vendedor, p.Inicio, p.Fim, fechamento));
    }

    private static async Task<ResumoPeriodo> Resumo(CobrancaDbContext db, Usuario v, DateOnly inicio, DateOnly fim, Fechamento? fechamento)
    {
        var de = Relogio.InicioDoDia(inicio);
        var ate = Relogio.InicioDoDia(fim.AddDays(1));

        var vendas = await db.Vendas.AsNoTracking().Include(x => x.Itens)
            .Where(x => x.VendedorId == v.Id && x.CriadaEm >= de && x.CriadaEm < ate).ToListAsync();
        var crediario = vendas.Where(x => x.Modalidade == ModalidadeVenda.Crediario).ToList();
        var acertos = await db.Acertos.AsNoTracking().Include(a => a.Itens).ThenInclude(i => i.Item)
            .Where(a => a.RealizadoPorId == v.Id && a.RealizadoEm >= de && a.RealizadoEm < ate).ToListAsync();
        var pagamentos = await db.Pagamentos.AsNoTracking()
            .Where(x => x.RecebidoPorId == v.Id && x.RecebidoEm >= de && x.RecebidoEm < ate).ToListAsync();
        var descontos = await db.DescontosParcela.AsNoTracking()
            .Where(x => x.ConcedidoPorId == v.Id && x.ConcedidoEm >= de && x.ConcedidoEm < ate).SumAsync(x => x.Valor);
        var despesas = await db.Despesas.AsNoTracking()
            .Where(x => x.UsuarioId == v.Id && x.Data >= inicio && x.Data <= fim).SumAsync(x => x.Valor);

        var entradas = crediario.Sum(x => x.Entrada);
        var recebido = pagamentos.Sum(x => x.Valor);
        if (fechamento is null)
            fechamento = await db.Fechamentos.AsNoTracking().FirstOrDefaultAsync(f => f.VendedorId == v.Id && f.Inicio == inicio && f.Fim == fim);

        return new ResumoPeriodo(v.Id, v.Nome, inicio, fim, crediario.Count, crediario.Sum(x => x.Total), entradas,
            vendas.Count - crediario.Count, acertos.Count, acertos.Sum(a => a.ValorAPagar), recebido,
            pagamentos.GroupBy(x => x.Forma).ToDictionary(g => g.Key, g => g.Sum(x => x.Valor)),
            descontos, despesas, recebido + entradas - despesas, fechamento is null ? null : FechamentoDto(fechamento));
    }

    private static FechamentoDto FechamentoDto(Fechamento x) => new(x.Id, x.VendedorId, x.Inicio, x.Fim, x.FechadoEm, x.FechadoPorId);
}
