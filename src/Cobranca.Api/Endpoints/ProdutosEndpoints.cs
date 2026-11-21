using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Endpoints;

/// <summary>Cor, tamanho e voltagem vêm vazios quando não se aplicam. Descrição: "Azul · Casal · 220V".</summary>
public record VariacaoResposta(Guid Id, string Cor, string Tamanho, string Voltagem, string Descricao, decimal Preco,
    int Estoque, int QuantidadeAvariada, bool PrecisaReposicao, bool Ativo);

/// <summary>Preço: o menor entre as variações ativas ("a partir de"). Estoque: a soma das variações ativas.</summary>
public record ProdutoResposta(Guid Id, string Nome, Guid? CategoriaId, string? Categoria, decimal Preco, string? FotoUrl,
    int Estoque, int QuantidadeAvariada, bool PrecisaReposicao, bool Ativo, IReadOnlyList<VariacaoResposta> Variacoes);

public record VariacaoPedido(string? Cor, string? Tamanho, string? Voltagem, decimal Preco, int EstoqueInicial = 0);

/// <summary>Sem variações, o produto nasce com uma só, no preço e estoque informados.</summary>
public record ProdutoPedido(string Nome, decimal Preco, Guid? CategoriaId, string? FotoUrl, int EstoqueInicial = 0, List<VariacaoPedido>? Variacoes = null);

/// <summary>Preço só vale para produto de variação única (com várias, muda em cada variação).</summary>
public record ProdutoAlteracao(string Nome, decimal? Preco, Guid? CategoriaId, string? FotoUrl);
public record VariacaoAlteracao(string? Cor, string? Tamanho, string? Voltagem, decimal Preco);
public record QuantidadePedido(int Quantidade);
public record ContagemPedido(int Contagem);
public record CategoriaPedido(string Nome);
public record CategoriaResposta(Guid Id, string Nome);
public record FotoPedido(string DataUrl);
public record MovimentoResposta(Guid Id, Guid VariacaoId, TipoMovimentoEstoque Tipo, LocalEstoque Local, int Quantidade, Guid UsuarioId,
    Guid? ItemVendaId, Guid? OcorrenciaId, DateTime CriadoEm);

/// <summary>
/// Seção 3 (catálogo) e estoque. O vendedor consulta o catálogo e o estoque da loja inteira,
/// para saber o que oferecer; só o dono cadastra, muda preço e mexe no estoque.
/// O estoque é contado por variação (cor, tamanho, voltagem); o do produto é a soma delas.
/// </summary>
public static class ProdutosEndpoints
{
    public static void Mapear(IEndpointRouteBuilder app)
    {
        var leitura = app.MapGroup("").RequireAuthorization().WithTags("Catálogo e estoque");
        var dono = app.MapGroup("").RequireAuthorization(Politicas.Dono).WithTags("Catálogo e estoque");

        // ---------------------------------------------------------------- Consulta (dono e vendedor)

        // Lista para a tela de estoque e para escolher produtos na venda.
        // O vendedor só vê os ativos, e só as variações ativas (RN-13: inativo não pode ser vendido).
        leitura.MapGet("/produtos", async (UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct,
            string? busca, Guid? categoriaId, bool? somenteComEstoque, bool? incluirInativos) =>
        {
            var consulta = db.Produtos.AsNoTracking().Include(p => p.Variacoes).AsQueryable();
            if (eu.EhVendedor || incluirInativos != true) consulta = consulta.Where(p => p.Ativo);
            if (categoriaId is not null) consulta = consulta.Where(p => p.CategoriaId == categoriaId);
            if (!string.IsNullOrWhiteSpace(busca))
                consulta = consulta.Where(p => EF.Functions.ILike(p.Nome, $"%{busca.Trim()}%"));

            var produtos = await consulta.OrderBy(p => p.Nome).ToListAsync(ct);
            var lista = await Montar(db, produtos, inativasTambem: eu.EhDono, ct);
            if (somenteComEstoque == true) lista = lista.Where(p => p.Estoque > 0).ToList();
            return Results.Ok(lista);
        });

        leitura.MapGet("/produtos/{id:guid}", async (Guid id, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            var produto = await db.Produtos.AsNoTracking().Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null || (eu.EhVendedor && !produto.Ativo)) return Respostas.NaoEncontrado("Produto");
            return Results.Ok((await Montar(db, [produto], inativasTambem: eu.EhDono, ct))[0]);
        });

        leitura.MapGet("/categorias", async (CobrancaDbContext db, CancellationToken ct) =>
            Results.Ok(await db.Categorias.AsNoTracking().OrderBy(c => c.Nome)
                .Select(c => new CategoriaResposta(c.Id, c.Nome)).ToListAsync(ct)));

        // ---------------------------------------------------------------- Produto (só o dono)

        dono.MapPost("/categorias", async (CategoriaPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            var categoria = new Categoria(eu.LojaId, pedido.Nome ?? "");
            db.Categorias.Add(categoria);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/categorias/{categoria.Id}", new CategoriaResposta(categoria.Id, categoria.Nome));
        });

        dono.MapPost("/produtos", async (ProdutoPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (pedido.CategoriaId is { } cat && !await db.Categorias.AnyAsync(c => c.Id == cat, ct))
                return Respostas.NaoEncontrado("Categoria");
            var variacoes = pedido.Variacoes is { Count: > 0 } lista ? lista : [new VariacaoPedido(null, null, null, pedido.Preco, pedido.EstoqueInicial)];
            if (variacoes.Any(v => v.EstoqueInicial < 0)) return Respostas.Regra("RN-11", "O estoque inicial não pode ser negativo.");

            // A primeira variação vira a padrão criada com o produto; as outras são acrescentadas.
            var primeira = variacoes[0];
            var produto = new Produto(eu.LojaId, pedido.Nome ?? "", primeira.Preco, eu.Id, pedido.CategoriaId, pedido.FotoUrl);
            produto.VariacaoUnica.Alterar(produto, primeira.Cor, primeira.Tamanho, primeira.Voltagem, primeira.Preco);
            var criadas = new List<(Variacao v, int estoque)> { (produto.Variacoes[0], primeira.EstoqueInicial) };
            foreach (var v in variacoes.Skip(1))
                criadas.Add((produto.AdicionarVariacao(v.Cor, v.Tamanho, v.Voltagem, v.Preco), v.EstoqueInicial));

            db.Produtos.Add(produto);
            foreach (var (v, estoque) in criadas.Where(c => c.estoque > 0))
                db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(v, estoque, eu.Id));
            await db.SaveChangesAsync(ct);
            return Results.Created($"/produtos/{produto.Id}", (await Montar(db, [produto], true, ct))[0]);
        });

        dono.MapPut("/produtos/{id:guid}", async (Guid id, ProdutoAlteracao pedido, CobrancaDbContext db, CancellationToken ct) =>
        {
            var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null) return Respostas.NaoEncontrado("Produto");
            if (pedido.CategoriaId is { } cat && !await db.Categorias.AnyAsync(c => c.Id == cat, ct))
                return Respostas.NaoEncontrado("Categoria");

            produto.Alterar(pedido.Nome ?? "", pedido.CategoriaId);
            produto.AlterarFoto(pedido.FotoUrl);
            if (pedido.Preco is { } preco)
            {
                if (produto.Variacoes.Count > 1) return Respostas.Regra("RN-09", "Este produto tem variações: mude o preço em cada uma.");
                produto.AlterarPreco(preco);
            }
            await db.SaveChangesAsync(ct);
            return Results.Ok((await Montar(db, [produto], true, ct))[0]);
        });

        // RN-13: produto não é excluído, só sai do catálogo.
        dono.MapPost("/produtos/{id:guid}/desativar", (Guid id, CobrancaDbContext db, CancellationToken ct) =>
            AlterarProduto(db, id, p => p.Desativar(), ct));
        dono.MapPost("/produtos/{id:guid}/reativar", (Guid id, CobrancaDbContext db, CancellationToken ct) =>
            AlterarProduto(db, id, p => p.Reativar(), ct));

        // Foto do produto: o celular reduz a imagem e manda como data URL.
        dono.MapPost("/produtos/{id:guid}/foto", async (Guid id, FotoPedido pedido, CobrancaDbContext db, Arquivos arquivos, CancellationToken ct) =>
        {
            var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null) return Respostas.NaoEncontrado("Produto");
            var caminho = await arquivos.SalvarAsync(pedido.DataUrl, ct);
            if (caminho is null) return Respostas.Regra("RN-09", "Envie uma foto JPG, PNG ou WEBP de até 2 MB.");
            var antiga = produto.FotoUrl;
            produto.AlterarFoto(caminho);
            await db.SaveChangesAsync(ct);
            arquivos.Apagar(antiga);
            return Results.Ok((await Montar(db, [produto], true, ct))[0]);
        });

        dono.MapDelete("/produtos/{id:guid}/foto", async (Guid id, CobrancaDbContext db, Arquivos arquivos, CancellationToken ct) =>
        {
            var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null) return Respostas.NaoEncontrado("Produto");
            var antiga = produto.FotoUrl;
            produto.AlterarFoto(null);
            await db.SaveChangesAsync(ct);
            arquivos.Apagar(antiga);
            return Results.Ok((await Montar(db, [produto], true, ct))[0]);
        });

        // Histórico de onde cada unidade foi parar.
        dono.MapGet("/produtos/{id:guid}/movimentos", async (Guid id, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (!await db.Produtos.AnyAsync(p => p.Id == id, ct)) return Respostas.NaoEncontrado("Produto");
            var movimentos = await db.MovimentosEstoque.AsNoTracking()
                .Where(m => m.ProdutoId == id)
                .OrderByDescending(m => m.CriadoEm)
                .Select(m => new MovimentoResposta(m.Id, m.VariacaoId, m.Tipo, m.Local, m.Quantidade, m.UsuarioId, m.ItemVendaId, m.OcorrenciaId, m.CriadoEm))
                .ToListAsync(ct);
            return Results.Ok(movimentos);
        });

        // ---------------------------------------------------------------- Variações (só o dono)

        dono.MapPost("/produtos/{id:guid}/variacoes", async (Guid id, VariacaoPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (pedido.EstoqueInicial < 0) return Respostas.Regra("RN-11", "O estoque inicial não pode ser negativo.");
            var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null) return Respostas.NaoEncontrado("Produto");
            var nova = produto.AdicionarVariacao(pedido.Cor, pedido.Tamanho, pedido.Voltagem, pedido.Preco);
            db.Variacoes.Add(nova);
            if (pedido.EstoqueInicial > 0) db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(nova, pedido.EstoqueInicial, eu.Id));
            await db.SaveChangesAsync(ct);
            return Results.Created($"/produtos/{id}", (await Montar(db, [produto], true, ct))[0]);
        });

        dono.MapPut("/variacoes/{id:guid}", (Guid id, VariacaoAlteracao pedido, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, (p, v) => { v.Alterar(p, pedido.Cor, pedido.Tamanho, pedido.Voltagem, pedido.Preco); return []; }, ct));

        dono.MapPost("/variacoes/{id:guid}/desativar", (Guid id, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, (_, v) => { v.Desativar(); return []; }, ct));
        dono.MapPost("/variacoes/{id:guid}/reativar", (Guid id, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, (_, v) => { v.Reativar(); return []; }, ct));

        // Estoque de uma variação: chegou mercadoria, contagem física e avaria (RN-48).
        dono.MapPost("/variacoes/{id:guid}/entradas", (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, (_, v) => [MovimentoEstoque.Entrada(v, pedido.Quantidade, eu.Id)], ct));

        dono.MapPost("/variacoes/{id:guid}/contagem", async (Guid id, ContagemPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (pedido.Contagem < 0) return Respostas.Regra("RN-11", "A contagem não pode ser negativa.");
            var saldo = await db.MovimentosEstoque.Where(m => m.VariacaoId == id && m.Local == LocalEstoque.Disponivel).SumAsync(m => m.Quantidade, ct);
            return await AlterarVariacao(db, id, (_, v) => pedido.Contagem == saldo ? [] : [MovimentoEstoque.Ajuste(v, pedido.Contagem - saldo, eu.Id)], ct);
        });

        dono.MapPost("/variacoes/{id:guid}/avarias", (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, (_, v) =>
            {
                var (saida, entrada) = MovimentoEstoque.Avaria(v, pedido.Quantidade, eu.Id);
                return [saida, entrada];
            }, ct));

        // Atalhos para produto de variação única (a tela antiga de produtos): repassam para a variação.
        dono.MapPost("/produtos/{id:guid}/entradas", async (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            await DaVariacaoUnica(db, id, ct) is { } v
                ? await AlterarVariacao(db, v, (_, x) => [MovimentoEstoque.Entrada(x, pedido.Quantidade, eu.Id)], ct)
                : Respostas.NaoEncontrado("Produto"));

        dono.MapPost("/produtos/{id:guid}/contagem", async (Guid id, ContagemPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (pedido.Contagem < 0) return Respostas.Regra("RN-11", "A contagem não pode ser negativa.");
            if (await DaVariacaoUnica(db, id, ct) is not { } v) return Respostas.NaoEncontrado("Produto");
            var saldo = await db.MovimentosEstoque.Where(m => m.VariacaoId == v && m.Local == LocalEstoque.Disponivel).SumAsync(m => m.Quantidade, ct);
            return await AlterarVariacao(db, v, (_, x) => pedido.Contagem == saldo ? [] : [MovimentoEstoque.Ajuste(x, pedido.Contagem - saldo, eu.Id)], ct);
        });

        dono.MapPost("/produtos/{id:guid}/avarias", async (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            await DaVariacaoUnica(db, id, ct) is { } v
                ? await AlterarVariacao(db, v, (_, x) =>
                {
                    var (saida, entrada) = MovimentoEstoque.Avaria(x, pedido.Quantidade, eu.Id);
                    return [saida, entrada];
                }, ct)
                : Respostas.NaoEncontrado("Produto"));
    }

    /// <summary>Id da única variação do produto; com várias, a regra do domínio recusa com uma mensagem clara.</summary>
    private static async Task<Guid?> DaVariacaoUnica(CobrancaDbContext db, Guid produtoId, CancellationToken ct)
    {
        var produto = await db.Produtos.AsNoTracking().Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == produtoId, ct);
        return produto?.VariacaoUnica.Id;
    }

    internal static async Task<List<ProdutoResposta>> Montar(CobrancaDbContext db, IReadOnlyList<Produto> produtos, bool inativasTambem, CancellationToken ct)
    {
        var ids = produtos.Select(p => p.Id).ToList();
        var saldos = await Consultas.SaldosPorVariacaoAsync(db, ids, ct);
        var categoriaIds = produtos.Where(p => p.CategoriaId.HasValue).Select(p => p.CategoriaId!.Value).Distinct().ToList();
        var categorias = await db.Categorias.AsNoTracking().Where(c => categoriaIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Nome, ct);

        return produtos.Select(p =>
        {
            var variacoes = p.Variacoes
                .Where(v => inativasTambem || v.Ativo)
                .OrderBy(v => v.Cor).ThenBy(v => v.Tamanho).ThenBy(v => v.Voltagem)
                .Select(v =>
                {
                    var s = saldos.GetValueOrDefault(v.Id, SaldoEstoque.Zero);
                    return new VariacaoResposta(v.Id, v.Cor, v.Tamanho, v.Voltagem, v.Descricao, v.Preco,
                        s.Disponivel, s.Avariado, PrecisaReposicao: v.Ativo && s.Disponivel <= 0, v.Ativo);
                }).ToList();
            var ativas = variacoes.Where(v => v.Ativo).ToList();
            return new ProdutoResposta(p.Id, p.Nome, p.CategoriaId,
                p.CategoriaId is { } c ? categorias.GetValueOrDefault(c) : null,
                p.PrecoAPartirDe, p.FotoUrl,
                ativas.Sum(v => v.Estoque), variacoes.Sum(v => v.QuantidadeAvariada),
                PrecisaReposicao: ativas.Any(v => v.PrecisaReposicao), // RN-12: alguma variação acabou
                p.Ativo, variacoes);
        }).ToList();
    }

    private static async Task<IResult> AlterarProduto(CobrancaDbContext db, Guid id, Action<Produto> alterar, CancellationToken ct)
    {
        var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (produto is null) return Respostas.NaoEncontrado("Produto");
        alterar(produto);
        await db.SaveChangesAsync(ct);
        return Results.Ok((await Montar(db, [produto], true, ct))[0]);
    }

    /// <summary>Carrega a variação com o produto, aplica a mudança e grava os movimentos de estoque que ela gerar.</summary>
    private static async Task<IResult> AlterarVariacao(CobrancaDbContext db, Guid variacaoId,
        Func<Produto, Variacao, MovimentoEstoque[]> alterar, CancellationToken ct)
    {
        var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Variacoes.Any(v => v.Id == variacaoId), ct);
        if (produto is null) return Respostas.NaoEncontrado("Variação");
        var variacao = produto.Variacoes.First(v => v.Id == variacaoId);
        db.MovimentosEstoque.AddRange(alterar(produto, variacao));
        await db.SaveChangesAsync(ct);
        return Results.Ok((await Montar(db, [produto], true, ct))[0]);
    }
}
