using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Endpoints;

/// <summary>
/// Cor e tamanho vêm nulos quando não se aplicam (a variação "padrão"). Descrição: "Azul · Casal".
/// Preco é o que vale na venda: o próprio da variação ou, sem ele, o do produto.
/// Estoque: o que a loja tem fora dos avariados (depósito + vendedores); EstoqueDeposito: só o depósito.
/// </summary>
public record VariacaoResposta(Guid Id, string? Cor, string? Tamanho, string? Codigo, string Descricao, decimal Preco, decimal? PrecoProprio,
    int Estoque, int QuantidadeAvariada, int EstoqueDeposito, bool PrecisaReposicao, bool Ativo);

/// <summary>Preço: o base do produto. PrecoAPartirDe: o menor entre as variações ativas. Estoque: a soma das variações ativas.</summary>
public record ProdutoResposta(Guid Id, string Nome, Guid? CategoriaId, string? Categoria, decimal Preco, decimal PrecoAPartirDe, string? FotoUrl,
    int Estoque, int QuantidadeAvariada, bool PrecisaReposicao, bool Ativo, IReadOnlyList<VariacaoResposta> Variacoes);

/// <summary>Preço vazio: vale o do produto.</summary>
public record VariacaoPedido(string? Cor, string? Tamanho, decimal? Preco = null, int EstoqueInicial = 0, string? Codigo = null);

/// <summary>Sem variações, o produto nasce só com a padrão, no estoque informado.</summary>
public record ProdutoPedido(string Nome, decimal Preco, Guid? CategoriaId, string? FotoUrl, int EstoqueInicial = 0, List<VariacaoPedido>? Variacoes = null);

public record ProdutoAlteracao(string Nome, decimal? Preco, Guid? CategoriaId, string? FotoUrl);
public record VariacaoAlteracao(string? Cor, string? Tamanho, decimal? Preco = null, string? Codigo = null);
public record QuantidadePedido(int Quantidade);
public record ContagemPedido(int Contagem);
public record CategoriaPedido(string Nome);
public record CategoriaResposta(Guid Id, string Nome);
public record FotoPedido(string DataUrl);
public record MovimentoResposta(Guid Id, Guid VariacaoId, TipoMovimentoEstoque Tipo, Guid LocalId, string Local, TipoLocalEstoque TipoLocal,
    int Quantidade, Guid UsuarioId, Guid? ItemVendaId, Guid? OcorrenciaId, Guid? AcertoId, Guid? TransferenciaId, DateTime CriadoEm);

/// <summary>
/// Seção 3 (catálogo) e estoque. O vendedor consulta o catálogo e o estoque da loja inteira,
/// para saber o que oferecer; só o dono cadastra, muda preço e mexe no estoque.
/// O estoque é contado por variação (cor/tamanho) e por local; o do produto é a soma delas.
/// Entrada, contagem e avaria aqui são sempre no depósito da loja.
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
            if (pedido.EstoqueInicial < 0 || pedido.Variacoes?.Any(v => v.EstoqueInicial < 0) == true)
                return Respostas.Regra("RN-11", "O estoque inicial não pode ser negativo.");

            var produto = new Produto(eu.LojaId, pedido.Nome ?? "", pedido.Preco, eu.Id, pedido.CategoriaId, pedido.FotoUrl);
            var criadas = new List<(Variacao v, int estoque)>();
            if (pedido.Variacoes is { Count: > 0 } variacoes)
            {
                // A primeira cor/tamanho transforma a variação padrão; as outras são acrescentadas.
                foreach (var v in variacoes)
                    criadas.Add((produto.AdicionarVariacao(v.Cor, v.Tamanho, v.Codigo, v.Preco), v.EstoqueInicial));
            }
            else criadas.Add((produto.Variacoes[0], pedido.EstoqueInicial));

            db.Produtos.Add(produto);
            if (criadas.Any(c => c.estoque > 0))
            {
                var deposito = await Locais.DepositoAsync(db, eu.LojaId, ct);
                foreach (var (v, estoque) in criadas.Where(c => c.estoque > 0))
                    db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(v, deposito, estoque, eu.Id));
            }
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
            if (pedido.Preco is { } preco) produto.AlterarPreco(preco); // vale para as variações sem preço próprio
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
            var movimentos = await (
                    from m in db.MovimentosEstoque.AsNoTracking()
                    join v in db.Variacoes on m.VariacaoId equals v.Id
                    join l in db.LocaisEstoque on m.LocalId equals l.Id
                    where v.ProdutoId == id
                    orderby m.CriadoEm descending
                    select new MovimentoResposta(m.Id, m.VariacaoId, m.Tipo, l.Id, l.Nome, l.Tipo, m.Quantidade, m.UsuarioId,
                        m.ItemVendaId, m.OcorrenciaId, m.AcertoId, m.TransferenciaId, m.CriadoEm))
                .ToListAsync(ct);
            return Results.Ok(movimentos);
        });

        // ---------------------------------------------------------------- Variações (só o dono)

        dono.MapPost("/produtos/{id:guid}/variacoes", async (Guid id, VariacaoPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (pedido.EstoqueInicial < 0) return Respostas.Regra("RN-11", "O estoque inicial não pode ser negativo.");
            var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == id, ct);
            if (produto is null) return Respostas.NaoEncontrado("Produto");
            var antes = produto.Variacoes.Count;
            var nova = produto.AdicionarVariacao(pedido.Cor, pedido.Tamanho, pedido.Codigo, pedido.Preco);
            if (produto.Variacoes.Count > antes) db.Variacoes.Add(nova); // se a padrão virou esta, ela já está gravada
            if (pedido.EstoqueInicial > 0)
                db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(nova, await Locais.DepositoAsync(db, eu.LojaId, ct), pedido.EstoqueInicial, eu.Id));
            await db.SaveChangesAsync(ct);
            return Results.Created($"/produtos/{id}", (await Montar(db, [produto], true, ct))[0]);
        });

        dono.MapPut("/variacoes/{id:guid}", (Guid id, VariacaoAlteracao pedido, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, v =>
            {
                v.Alterar(pedido.Cor, pedido.Tamanho, pedido.Codigo, pedido.Preco, v.FotoUrl);
                return Task.FromResult<MovimentoEstoque[]>([]);
            }, ct));

        dono.MapPost("/variacoes/{id:guid}/desativar", (Guid id, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, v => { v.Desativar(); return Task.FromResult<MovimentoEstoque[]>([]); }, ct));
        dono.MapPost("/variacoes/{id:guid}/reativar", (Guid id, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, v => { v.Reativar(); return Task.FromResult<MovimentoEstoque[]>([]); }, ct));

        // Estoque de uma variação no depósito: chegou mercadoria, contagem física e avaria (RN-48).
        dono.MapPost("/variacoes/{id:guid}/entradas", (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, v => Entrada(db, eu, v, pedido.Quantidade, ct), ct));

        dono.MapPost("/variacoes/{id:guid}/contagem", (Guid id, ContagemPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            pedido.Contagem < 0
                ? Task.FromResult(Respostas.Regra("RN-11", "A contagem não pode ser negativa."))
                : AlterarVariacao(db, id, v => Contagem(db, eu, v, pedido.Contagem, ct), ct));

        dono.MapPost("/variacoes/{id:guid}/avarias", (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, v => Avaria(db, eu, v, pedido.Quantidade, ct), ct));

        // Atalhos para produto sem cor nem tamanho: repassam para a variação única.
        dono.MapPost("/produtos/{id:guid}/entradas", async (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            await DaVariacaoUnica(db, id, ct) is { } v
                ? await AlterarVariacao(db, v, x => Entrada(db, eu, x, pedido.Quantidade, ct), ct)
                : Respostas.NaoEncontrado("Produto"));

        dono.MapPost("/produtos/{id:guid}/contagem", async (Guid id, ContagemPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (pedido.Contagem < 0) return Respostas.Regra("RN-11", "A contagem não pode ser negativa.");
            return await DaVariacaoUnica(db, id, ct) is { } v
                ? await AlterarVariacao(db, v, x => Contagem(db, eu, x, pedido.Contagem, ct), ct)
                : Respostas.NaoEncontrado("Produto");
        });

        dono.MapPost("/produtos/{id:guid}/avarias", async (Guid id, QuantidadePedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            await DaVariacaoUnica(db, id, ct) is { } v
                ? await AlterarVariacao(db, v, x => Avaria(db, eu, x, pedido.Quantidade, ct), ct)
                : Respostas.NaoEncontrado("Produto"));
    }

    private static async Task<MovimentoEstoque[]> Entrada(CobrancaDbContext db, UsuarioLogado eu, Variacao v, int quantidade, CancellationToken ct) =>
        [MovimentoEstoque.Entrada(v, await Locais.DepositoAsync(db, eu.LojaId, ct), quantidade, eu.Id)];

    /// <summary>Contagem física do depósito: lança só a diferença.</summary>
    private static async Task<MovimentoEstoque[]> Contagem(CobrancaDbContext db, UsuarioLogado eu, Variacao v, int contagem, CancellationToken ct)
    {
        var deposito = await Locais.DepositoAsync(db, eu.LojaId, ct);
        var saldo = await db.MovimentosEstoque.Where(m => m.VariacaoId == v.Id && m.LocalId == deposito.Id).SumAsync(m => m.Quantidade, ct);
        return contagem == saldo ? [] : [MovimentoEstoque.Ajuste(v, deposito, contagem - saldo, eu.Id)];
    }

    /// <summary>RN-48: sai do depósito e vai para os avariados.</summary>
    private static async Task<MovimentoEstoque[]> Avaria(CobrancaDbContext db, UsuarioLogado eu, Variacao v, int quantidade, CancellationToken ct)
    {
        var deposito = await Locais.DepositoAsync(db, eu.LojaId, ct);
        var avariados = await Locais.AvariadosAsync(db, eu.LojaId, ct);
        var (saida, entrada) = MovimentoEstoque.Avaria(v, deposito, avariados, quantidade, eu.Id);
        return [saida, entrada];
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
        var deposito = await db.LocaisEstoque.AsNoTracking().Where(l => l.Tipo == TipoLocalEstoque.Deposito).Select(l => (Guid?)l.Id).FirstOrDefaultAsync(ct);
        var variacaoIds = produtos.SelectMany(p => p.Variacoes).Select(v => v.Id).ToList();
        var noDeposito = deposito is { } d ? await Locais.SaldosNoLocalAsync(db, d, variacaoIds, ct) : [];
        var categoriaIds = produtos.Where(p => p.CategoriaId.HasValue).Select(p => p.CategoriaId!.Value).Distinct().ToList();
        var categorias = await db.Categorias.AsNoTracking().Where(c => categoriaIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Nome, ct);

        return produtos.Select(p =>
        {
            var variacoes = p.Variacoes
                .Where(v => inativasTambem || v.Ativo)
                .OrderBy(v => v.Cor).ThenBy(v => v.Tamanho)
                .Select(v =>
                {
                    var s = saldos.GetValueOrDefault(v.Id, SaldoEstoque.Zero);
                    return new VariacaoResposta(v.Id, v.Cor, v.Tamanho, v.Codigo, v.Descricao, v.Preco, v.PrecoProprio,
                        s.Disponivel, s.Avariado, noDeposito.GetValueOrDefault(v.Id), PrecisaReposicao: v.Ativo && s.Disponivel <= 0, v.Ativo);
                }).ToList();
            var ativas = variacoes.Where(v => v.Ativo).ToList();
            return new ProdutoResposta(p.Id, p.Nome, p.CategoriaId,
                p.CategoriaId is { } c ? categorias.GetValueOrDefault(c) : null,
                p.Preco, ativas.Count > 0 ? ativas.Min(v => v.Preco) : p.Preco, p.FotoUrl,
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
        Func<Variacao, Task<MovimentoEstoque[]>> alterar, CancellationToken ct)
    {
        var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Variacoes.Any(v => v.Id == variacaoId), ct);
        if (produto is null) return Respostas.NaoEncontrado("Variação");
        var variacao = produto.Variacoes.First(v => v.Id == variacaoId);
        db.MovimentosEstoque.AddRange(await alterar(variacao));
        await db.SaveChangesAsync(ct);
        return Results.Ok((await Montar(db, [produto], true, ct))[0]);
    }
}
