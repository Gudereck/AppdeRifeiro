using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Endpoints;

public record ProdutoResposta(Guid Id, string Nome, Guid? CategoriaId, string? Categoria, decimal Preco, string? FotoUrl,
    int Estoque, int QuantidadeAvariada, bool PrecisaReposicao, bool Ativo);

public record ProdutoPedido(string Nome, decimal Preco, Guid? CategoriaId, string? FotoUrl, int EstoqueInicial = 0);
public record ProdutoAlteracao(string Nome, decimal Preco, Guid? CategoriaId, string? FotoUrl);
public record QuantidadePedido(int Quantidade);
public record ContagemPedido(int Contagem);
public record CategoriaPedido(string Nome);
public record FotoPedido(string DataUrl);
public record CategoriaResposta(Guid Id, string Nome);
public record MovimentoResposta(Guid Id, TipoMovimentoEstoque Tipo, LocalEstoque Local, int Quantidade, Guid UsuarioId,
    Guid? ItemVendaId, Guid? OcorrenciaId, DateTime CriadoEm);

/// <summary>
/// Seção 3 (catálogo) e estoque. O vendedor consulta o catálogo e o estoque da loja inteira,
/// para saber o que oferecer; só o dono cadastra, muda preço e mexe no estoque.
/// </summary>
public static class ProdutosEndpoints
{
    public static void Mapear(IEndpointRouteBuilder app)
    {
        var leitura = app.MapGroup("").RequireAuthorization().WithTags("Catálogo e estoque");
        var dono = app.MapGroup("").RequireAuthorization(Politicas.Dono).WithTags("Catálogo e estoque");

        // ---------------------------------------------------------------- Consulta (dono e vendedor)

        // Lista para a tela de estoque e para escolher produtos na venda.
        // O vendedor só vê os ativos (RN-13: inativo não pode ser vendido).
        leitura.MapGet("/produtos", async (UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct,
            string? busca, Guid? categoriaId, bool? somenteComEstoque, bool? incluirInativos) =>
        {
            var consulta = db.Produtos.AsNoTracking();
            if (eu.EhVendedor || incluirInativos != true) consulta = consulta.Where(p => p.Ativo);
            if (categoriaId is not null) consulta = consulta.Where(p => p.CategoriaId == categoriaId);
            if (!string.IsNullOrWhiteSpace(busca))
                consulta = consulta.Where(p => EF.Functions.ILike(p.Nome, $"%{busca.Trim()}%"));

            var produtos = await consulta.OrderBy(p => p.Nome).ToListAsync(ct);
            var lista = await Montar(db, produtos, ct);
            if (somenteComEstoque == true) lista = lista.Where(p => p.Estoque > 0).ToList();
            return Results.Ok(lista);
        });

        leitura.MapGet("/produtos/{id:guid}", async (Guid id, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            var produto = await db.Produtos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null || (eu.EhVendedor && !produto.Ativo)) return Respostas.NaoEncontrado("Produto");
            return Results.Ok((await Montar(db, [produto], ct))[0]);
        });

        leitura.MapGet("/categorias", async (CobrancaDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Categorias.AsNoTracking().OrderBy(c => c.Nome)
                .Select(c => new CategoriaResposta(c.Id, c.Nome)).ToListAsync(ct)));

        // ---------------------------------------------------------------- Só o dono

        dono.MapPost("/categorias", async (CategoriaPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            var categoria = new Categoria(eu.LojaId, pedido.Nome ?? "");
            db.Categorias.Add(categoria);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/categorias/{categoria.Id}", new CategoriaResposta(categoria.Id, categoria.Nome));
        });

        dono.MapPost("/produtos", async (ProdutoPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (pedido.EstoqueInicial < 0) return Respostas.Regra("RN-11", "O estoque inicial não pode ser negativo.");
            if (pedido.CategoriaId is { } cat && !await db.Categorias.AnyAsync(c => c.Id == cat, ct))
                return Respostas.NaoEncontrado("Categoria");

            var produto = new Produto(eu.LojaId, pedido.Nome ?? "", pedido.Preco, eu.Id, pedido.CategoriaId, pedido.FotoUrl);
            db.Produtos.Add(produto);
            if (pedido.EstoqueInicial > 0) db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(produto, pedido.EstoqueInicial, eu.Id));
            await db.SaveChangesAsync(ct);
            return Results.Created($"/produtos/{produto.Id}", (await Montar(db, [produto], ct))[0]);
        });

        dono.MapPut("/produtos/{id:guid}", async (Guid id, ProdutoAlteracao pedido, CobrancaDbContext db, CancellationToken ct) =>
        {
            var produto = await db.Produtos.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null) return Respostas.NaoEncontrado("Produto");
            if (pedido.CategoriaId is { } cat && !await db.Categorias.AnyAsync(c => c.Id == cat, ct))
                return Respostas.NaoEncontrado("Categoria");

            produto.Alterar(pedido.Nome ?? "", pedido.Preco, pedido.CategoriaId);
            produto.AlterarFoto(pedido.FotoUrl);
            await db.SaveChangesAsync(ct);
            return Results.Ok((await Montar(db, [produto], ct))[0]);
        });

        // RN-13: produto não é excluído, só sai do catálogo.
        dono.MapPost("/produtos/{id:guid}/desativar", (Guid id, CobrancaDbContext db, CancellationToken ct) =>
            AlterarProduto(db, id, p => p.Desativar(), ct));
        dono.MapPost("/produtos/{id:guid}/reativar", (Guid id, CobrancaDbContext db, CancellationToken ct) =>
            AlterarProduto(db, id, p => p.Reativar(), ct));

        // Chegou mercadoria.
        dono.MapPost("/produtos/{id:guid}/entradas", (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            Movimentar(db, id, p => [MovimentoEstoque.Entrada(p, pedido.Quantidade, eu.Id)], ct));

        // Contagem física: o sistema lança a diferença entre o contado e o saldo atual.
        dono.MapPost("/produtos/{id:guid}/contagem", async (Guid id, ContagemPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (pedido.Contagem < 0) return Respostas.Regra("RN-11", "A contagem não pode ser negativa.");
            var saldo = (await Consultas.SaldosAsync(db, [id], ct)).GetValueOrDefault(id, SaldoEstoque.Zero).Disponivel;
            if (pedido.Contagem == saldo) return await Movimentar(db, id, _ => [], ct);
            return await Movimentar(db, id, p => [MovimentoEstoque.Ajuste(p, pedido.Contagem - saldo, eu.Id)], ct);
        });

        // RN-48: unidades com defeito saem do disponível e vão para o avariado.
        dono.MapPost("/produtos/{id:guid}/avarias", (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            Movimentar(db, id, p =>
            {
                var (saida, entrada) = MovimentoEstoque.Avaria(p, pedido.Quantidade, eu.Id);
                return [saida, entrada];
            }, ct));

        // Foto do produto: o celular reduz a imagem e manda como data URL.
        dono.MapPost("/produtos/{id:guid}/foto", async (Guid id, FotoPedido pedido, CobrancaDbContext db, Arquivos arquivos, CancellationToken ct) =>
        {
            var produto = await db.Produtos.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null) return Respostas.NaoEncontrado("Produto");
            var caminho = await arquivos.SalvarAsync(pedido.DataUrl, ct);
            if (caminho is null) return Respostas.Regra("RN-09", "Envie uma foto JPG, PNG ou WEBP de até 2 MB.");
            var antiga = produto.FotoUrl;
            produto.AlterarFoto(caminho);
            await db.SaveChangesAsync(ct);
            arquivos.Apagar(antiga);
            return Results.Ok((await Montar(db, [produto], ct))[0]);
        });

        dono.MapDelete("/produtos/{id:guid}/foto", async (Guid id, CobrancaDbContext db, Arquivos arquivos, CancellationToken ct) =>
        {
            var produto = await db.Produtos.FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null) return Respostas.NaoEncontrado("Produto");
            var antiga = produto.FotoUrl;
            produto.AlterarFoto(null);
            await db.SaveChangesAsync(ct);
            arquivos.Apagar(antiga);
            return Results.Ok((await Montar(db, [produto], ct))[0]);
        });

        // Histórico de onde cada unidade foi parar.
        dono.MapGet("/produtos/{id:guid}/movimentos", async (Guid id, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (!await db.Produtos.AnyAsync(p => p.Id == id, ct)) return Respostas.NaoEncontrado("Produto");
            var movimentos = await db.MovimentosEstoque.AsNoTracking()
                .Where(m => m.ProdutoId == id)
                .OrderByDescending(m => m.CriadoEm)
                .Select(m => new MovimentoResposta(m.Id, m.Tipo, m.Local, m.Quantidade, m.UsuarioId, m.ItemVendaId, m.OcorrenciaId, m.CriadoEm))
                .ToListAsync(ct);
            return Results.Ok(movimentos);
        });
    }

    internal static async Task<List<ProdutoResposta>> Montar(CobrancaDbContext db, IReadOnlyList<Produto> produtos, CancellationToken ct)
    {
        var ids = produtos.Select(p => p.Id).ToList();
        var saldos = await Consultas.SaldosAsync(db, ids, ct);
        var categoriaIds = produtos.Where(p => p.CategoriaId.HasValue).Select(p => p.CategoriaId!.Value).Distinct().ToList();
        var categorias = await db.Categorias.AsNoTracking().Where(c => categoriaIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Nome, ct);

        return produtos.Select(p =>
        {
            var saldo = saldos.GetValueOrDefault(p.Id, SaldoEstoque.Zero);
            return new ProdutoResposta(p.Id, p.Nome, p.CategoriaId,
                p.CategoriaId is { } c ? categorias.GetValueOrDefault(c) : null,
                p.Preco, p.FotoUrl, saldo.Disponivel, saldo.Avariado,
                PrecisaReposicao: saldo.Disponivel <= 0, // RN-12
                p.Ativo);
        }).ToList();
    }

    private static async Task<IResult> AlterarProduto(CobrancaDbContext db, Guid id, Action<Produto> alterar, CancellationToken ct)
    {
        var produto = await db.Produtos.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (produto is null) return Respostas.NaoEncontrado("Produto");
        alterar(produto);
        await db.SaveChangesAsync(ct);
        return Results.Ok((await Montar(db, [produto], ct))[0]);
    }

    private static async Task<IResult> Movimentar(CobrancaDbContext db, Guid id, Func<Produto, MovimentoEstoque[]> movimentos, CancellationToken ct)
    {
        var produto = await db.Produtos.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (produto is null) return Respostas.NaoEncontrado("Produto");
        db.MovimentosEstoque.AddRange(movimentos(produto));
        await db.SaveChangesAsync(ct);
        return Results.Ok((await Montar(db, [produto], ct))[0]);
    }
}
