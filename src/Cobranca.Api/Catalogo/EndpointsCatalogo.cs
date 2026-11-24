using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Api.Fotos;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Catalogo;

public record CategoriaDto(Guid Id, string Nome);
public record NovaCategoria(string? Nome);

/// <summary>
/// Estoque: Disponivel = depósito + estoque de todos os vendedores (pode ser negativo, RN-12);
/// Avariado = separado por defeito (RN-48); Comigo = o que está com o vendedor logado (null para o dono).
/// </summary>
public record ProdutoDto(Guid Id, string Nome, decimal Preco, Guid? CategoriaId, string? Categoria, string? FotoUrl, bool Ativo,
    Guid CadastradoPorId, int EstoqueDisponivel, int EstoqueAvariado, int? EstoqueComigo, bool PrecisaReposicao);

/// <summary>FotoUrl: endereço devolvido pelo POST /fotos/produtos (só o dono envia foto de produto).</summary>
public record NovoProduto(string? Nome, decimal Preco, Guid? CategoriaId, string? FotoUrl);
public record AlteracaoProduto(string? Nome, decimal Preco, Guid? CategoriaId, string? FotoUrl);

/// <summary>Seção 3: catálogo da loja (RN-09 a RN-13).</summary>
public static class EndpointsCatalogo
{
    public static void MapCatalogo(this IEndpointRouteBuilder app)
    {
        var c = app.MapGroup("/categorias").WithTags("Catálogo");
        c.MapGet("", async (CobrancaDbContext db) =>
            Results.Ok(await db.Categorias.AsNoTracking().OrderBy(x => x.Nome).Select(x => new CategoriaDto(x.Id, x.Nome)).ToListAsync()));
        c.MapPost("", CriarCategoria).RequireAuthorization(Politicas.Dono);

        var p = app.MapGroup("/produtos").WithTags("Catálogo");
        p.MapGet("", Listar);
        p.MapGet("/{id:guid}", Obter);
        p.MapPost("", Criar);
        p.MapPut("/{id:guid}", Alterar).RequireAuthorization(Politicas.Dono);
        p.MapPost("/{id:guid}/desativar", (Guid id, Sessao eu, CobrancaDbContext db) => Ativar(id, false, eu, db)).RequireAuthorization(Politicas.Dono);
        p.MapPost("/{id:guid}/reativar", (Guid id, Sessao eu, CobrancaDbContext db) => Ativar(id, true, eu, db)).RequireAuthorization(Politicas.Dono);
    }

    private static async Task<IResult> CriarCategoria(NovaCategoria n, Sessao eu, CobrancaDbContext db)
    {
        var nome = n.Nome?.Trim() ?? "";
        if (await db.Categorias.AnyAsync(x => x.Nome == nome)) return Erro.Conflito("Já existe uma categoria com este nome.");
        var categoria = new Categoria(eu.LojaId, nome);
        db.Categorias.Add(categoria);
        await db.SaveChangesAsync();
        return Results.Created($"/categorias/{categoria.Id}", new CategoriaDto(categoria.Id, categoria.Nome));
    }

    /// <summary>Sem incluirInativos, só o que está no catálogo (RN-13).</summary>
    private static async Task<IResult> Listar(bool? incluirInativos, Sessao eu, CobrancaDbContext db)
    {
        var q = db.Produtos.AsNoTracking();
        if (incluirInativos != true) q = q.Where(x => x.Ativo);
        return Results.Ok(await Montar(db, eu, await q.OrderBy(x => x.Nome).ToListAsync()));
    }

    private static async Task<IResult> Obter(Guid id, Sessao eu, CobrancaDbContext db)
    {
        var produto = await db.Produtos.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return produto is null ? Erro.NaoEncontrado("Produto") : Results.Ok((await Montar(db, eu, [produto]))[0]);
    }

    /// <summary>RN-09 e RN-10: dono e vendedor cadastram; quem cadastrou fica só como histórico.</summary>
    private static async Task<IResult> Criar(NovoProduto n, Sessao eu, CobrancaDbContext db)
    {
        if (n.CategoriaId is { } cat && !await db.Categorias.AnyAsync(x => x.Id == cat)) return Erro.Regra("Categoria não encontrada.");
        var produto = new Produto(eu.LojaId, n.Nome ?? "", n.Preco, eu.UsuarioId, n.CategoriaId,
            EnderecoFoto.Conferir(n.FotoUrl, eu.LojaId, TipoFoto.Produtos));
        db.Produtos.Add(produto);
        await db.SaveChangesAsync();
        return Results.Created($"/produtos/{produto.Id}", (await Montar(db, eu, [produto]))[0]);
    }

    /// <summary>Só o dono muda o preço. Vendas antigas não mudam: o preço delas ficou congelado (RN-17).</summary>
    private static async Task<IResult> Alterar(Guid id, AlteracaoProduto a, Sessao eu, CobrancaDbContext db)
    {
        var produto = await db.Produtos.FirstOrDefaultAsync(x => x.Id == id);
        if (produto is null) return Erro.NaoEncontrado("Produto");
        Categoria? categoria = null;
        if (a.CategoriaId is { } cat && (categoria = await db.Categorias.FirstOrDefaultAsync(x => x.Id == cat)) is null)
            return Erro.Regra("Categoria não encontrada.");
        produto.AlterarNome(a.Nome ?? "");
        produto.AlterarPreco(a.Preco);
        produto.DefinirCategoria(categoria);
        produto.AlterarFoto(EnderecoFoto.Conferir(a.FotoUrl, eu.LojaId, TipoFoto.Produtos));
        await db.SaveChangesAsync();
        return Results.Ok((await Montar(db, eu, [produto]))[0]);
    }

    /// <summary>RN-13: produto não é excluído, só sai do catálogo.</summary>
    private static async Task<IResult> Ativar(Guid id, bool ativo, Sessao eu, CobrancaDbContext db)
    {
        var produto = await db.Produtos.FirstOrDefaultAsync(x => x.Id == id);
        if (produto is null) return Erro.NaoEncontrado("Produto");
        if (ativo) produto.Reativar(); else produto.Desativar();
        await db.SaveChangesAsync();
        return Results.Ok((await Montar(db, eu, [produto]))[0]);
    }

    internal static async Task<List<ProdutoDto>> Montar(CobrancaDbContext db, Sessao eu, IReadOnlyList<Produto> produtos)
    {
        var ids = produtos.Select(p => p.Id).ToList();
        var locais = await db.LocaisEstoque.AsNoTracking().ToDictionaryAsync(l => l.Id);
        var saldos = await db.MovimentosEstoque.Where(m => ids.Contains(m.ProdutoId))
            .GroupBy(m => new { m.ProdutoId, m.LocalId })
            .Select(g => new { g.Key.ProdutoId, g.Key.LocalId, Saldo = g.Sum(m => m.Quantidade) })
            .ToListAsync();
        var categorias = await db.Categorias.AsNoTracking().ToDictionaryAsync(c => c.Id, c => c.Nome);
        var porProduto = saldos.ToLookup(s => s.ProdutoId);

        return produtos.Select(p =>
        {
            var doProduto = porProduto[p.Id].Where(s => locais.ContainsKey(s.LocalId)).ToList();
            int Soma(Func<LocalEstoque, bool> filtro) => doProduto.Where(s => filtro(locais[s.LocalId])).Sum(s => s.Saldo);
            var disponivel = Soma(l => l.Tipo != TipoLocalEstoque.Avariados);
            return new ProdutoDto(p.Id, p.Nome, p.Preco, p.CategoriaId, p.CategoriaId is { } c ? categorias.GetValueOrDefault(c) : null,
                p.FotoUrl, p.Ativo, p.CadastradoPorId, disponivel, Soma(l => l.Tipo == TipoLocalEstoque.Avariados),
                eu.EhVendedor ? Soma(l => l.ResponsavelId == eu.UsuarioId) : null, disponivel <= 0);
        }).ToList();
    }
}
