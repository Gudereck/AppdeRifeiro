using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using Cobranca.Api.Autenticacao;
using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Telas;

/// <summary>
/// Rotas usadas pelas telas. A loja vem sempre do token (RN-02): ninguém escolhe a loja pela URL.
/// As regras ficam no domínio; aqui só se carrega, chama o domínio e grava.
/// </summary>
public static class TelasEndpoints
{
    public static void MapTelas(this IEndpointRouteBuilder app)
    {
        var loja = app.MapGroup("/telas").WithTags("Telas").RequireAuthorization(p => p.RequireClaim(LoginEndpoints.ClaimLoja));
        loja.AddEndpointFilter(TraduzirRegras);

        loja.MapGet("/dados", (CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct) => Leitura.DadosDaLoja(db, quem, ct));

        loja.MapPost("/clientes", CriarCliente);
        loja.MapPost("/vendas", CriarVenda);
        loja.MapPost("/vendas/{id:guid}/acerto", Acertar);
        loja.MapPost("/parcelas/{id:guid}/pagamentos", Receber);

        // Só o dono mexe no catálogo, na equipe e nas configurações
        var dono = loja.MapGroup("").RequireAuthorization(p => p.RequireClaim(LoginEndpoints.ClaimPerfil, nameof(PerfilUsuario.Dono)));
        dono.MapPost("/produtos", CriarProduto);
        dono.MapPut("/produtos/{id:guid}/preco", (Guid id, PrecoReq r, CobrancaDbContext db, CancellationToken ct) =>
            AlterarProduto(db, id, p => p.AlterarPreco(r.Preco), ct));
        dono.MapPut("/produtos/{id:guid}/foto", (Guid id, FotoReq r, CobrancaDbContext db, CancellationToken ct) =>
            AlterarProduto(db, id, p => p.AlterarFoto(r.FotoUrl), ct));
        dono.MapPut("/produtos/{id:guid}/ativo", (Guid id, AtivoReq r, CobrancaDbContext db, CancellationToken ct) =>
            AlterarProduto(db, id, p => { if (r.Ativo) p.Reativar(); else p.Desativar(); }, ct));
        // Estoque e avaria no produto valem para a variação padrão (produto sem cor/tamanho)
        dono.MapPost("/produtos/{id:guid}/estoque", (Guid id, EstoqueReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct) =>
            ComPadrao(db, id, v => AjustarEstoque(v, r, db, quem, ct), ct));
        dono.MapPost("/produtos/{id:guid}/avaria", (Guid id, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct) =>
            ComPadrao(db, id, v => RegistrarAvaria(v, db, quem, ct), ct));

        // Cores e tamanhos
        dono.MapPost("/produtos/{id:guid}/variacoes", AdicionarVariacao);
        dono.MapPut("/variacoes/{id:guid}", (Guid id, VariacaoReq r, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, v => v.Alterar(r.Cor, r.Tamanho, r.Codigo, r.Preco, r.FotoUrl), ct));
        dono.MapPut("/variacoes/{id:guid}/ativo", (Guid id, AtivoReq r, CobrancaDbContext db, CancellationToken ct) =>
            AlterarVariacao(db, id, v => { if (r.Ativo) v.Reativar(); else v.Desativar(); }, ct));
        dono.MapPost("/variacoes/{id:guid}/estoque", (Guid id, EstoqueReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct) =>
            ComVariacao(db, id, v => AjustarEstoque(v, r, db, quem, ct), ct));
        dono.MapPost("/variacoes/{id:guid}/avaria", (Guid id, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct) =>
            ComVariacao(db, id, v => RegistrarAvaria(v, db, quem, ct), ct));
        dono.MapPut("/usuarios/{id:guid}/ativo", AtivarUsuario);
        dono.MapPut("/loja", ConfigurarLoja);

        AdminEndpoints.Map(app);
    }

    /// <summary>Regra de negócio quebrada vira 400 com a mensagem em português (sem o código RN).</summary>
    internal static async ValueTask<object?> TraduzirRegras(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        try
        {
            return await next(ctx);
        }
        catch (RegraDeNegocioException e)
        {
            var texto = e.Message.StartsWith(e.Regra + ": ") ? e.Message[(e.Regra.Length + 2)..] : e.Message;
            return Results.Problem(detail: texto, statusCode: StatusCodes.Status400BadRequest);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Results.Problem(detail: "Outra pessoa alterou este registro agora. Atualize a tela e tente de novo.", statusCode: 409);
        }
    }

    private static IResult NaoEncontrado(string o) => Results.Problem(detail: $"{o} não encontrado.", statusCode: 404);
    private static IResult Proibido(string m) => Results.Problem(detail: m, statusCode: 403);

    private static DateOnly LerData(string? s, string campo) =>
        DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d : throw new RegraDeNegocioException("RN-20", $"Data inválida em {campo}.");

    private static T LerEnum<T>(string? s, string campo) where T : struct, Enum =>
        Enum.TryParse<T>(s, ignoreCase: true, out var v) && Enum.IsDefined(v) ? v : throw new RegraDeNegocioException("RN-20", $"Valor inválido em {campo}.");

    /// <summary>Onde a mercadoria de quem está logado fica: o estoque do vendedor, ou o depósito para o dono.</summary>
    private static async Task<LocalEstoque> LocalDe(CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var eu = quem.UsuarioId();
        if (quem.EhVendedor())
        {
            var meu = await db.LocaisEstoque.FirstOrDefaultAsync(l => l.ResponsavelId == eu, ct);
            if (meu is not null) return meu;
            var vendedor = await db.Usuarios.FirstAsync(u => u.Id == eu, ct);
            meu = LocalEstoque.DoVendedor(vendedor);
            db.LocaisEstoque.Add(meu);
            return meu;
        }
        return await Deposito(db, ct);
    }

    private static async Task<LocalEstoque> Deposito(CobrancaDbContext db, CancellationToken ct)
    {
        var deposito = await db.LocaisEstoque.FirstOrDefaultAsync(l => l.Tipo == TipoLocalEstoque.Deposito, ct);
        if (deposito is not null) return deposito;
        var lojaId = (await db.Usuarios.Select(u => u.LojaId).FirstAsync(ct));
        deposito = LocalEstoque.Deposito(lojaId);
        db.LocaisEstoque.Add(deposito);
        return deposito;
    }

    private static async Task<SituacaoAssinatura> SituacaoDaLoja(CobrancaDbContext db, Guid lojaId, CancellationToken ct)
    {
        var (a, _) = await Leitura.AssinaturaAtual(db, lojaId, ct);
        return a?.Situacao(Leitura.Hoje()) ?? SituacaoAssinatura.EmTeste;
    }

    private static async Task<VendaDto> VendaDto(CobrancaDbContext db, Guid id, CancellationToken ct)
    {
        var venda = await Leitura.VendasCompletas(db).AsNoTracking().FirstAsync(v => v.Id == id, ct);
        return Leitura.Venda(venda, await Leitura.VariacoesPorId(db, ct));
    }

    // ------------------------------------------------------------ Vendedor e dono

    private static async Task<IResult> CriarCliente(ClienteNovoReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var eu = await db.Usuarios.FirstAsync(u => u.Id == quem.UsuarioId(), ct);
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == eu.LojaId, ct);
        // RN-16: o cliente entra na carteira de quem cadastrou
        var cliente = new Cliente(r.Id ?? Guid.CreateVersion7(), eu.LojaId, eu.Id, r.Nome, r.Telefone,
            new Endereco(r.Logradouro.Trim(), r.Numero.Trim(), r.Bairro.Trim(), loja.Cidade, loja.UF,
                string.IsNullOrWhiteSpace(r.Complemento) ? null : r.Complemento.Trim(), null,
                string.IsNullOrWhiteSpace(r.Referencia) ? null : r.Referencia.Trim()));
        if (r.Latitude is { } lat && r.Longitude is { } lng) cliente.DefinirLocalizacao(lat, lng);
        db.Clientes.Add(cliente);
        await db.SaveChangesAsync(ct);
        return Results.Ok(Leitura.Cliente(cliente));
    }

    private static async Task<IResult> CriarVenda(VendaNovaReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var eu = quem.UsuarioId();
        var cliente = await db.Clientes.FirstOrDefaultAsync(c => c.Id == r.ClienteId, ct);
        if (cliente is null) return NaoEncontrado("Cliente");
        if (quem.EhVendedor() && cliente.VendedorId != eu) return Proibido("Este cliente é de outro vendedor.");
        if (r.Id is { } id && await db.Vendas.AnyAsync(v => v.Id == id, ct)) return Results.Ok(await VendaDto(db, id, ct)); // RN-42: repetição

        // Cada item aponta para a cor/tamanho; só o produto vale quando ele não tem opções (usa a padrão)
        var idsVariacao = r.Itens.Where(i => i.VariacaoId is not null).Select(i => i.VariacaoId!.Value).Distinct().ToList();
        var idsProduto = r.Itens.Where(i => i.VariacaoId is null && i.ProdutoId is not null).Select(i => i.ProdutoId!.Value).Distinct().ToList();
        if (r.Itens.Any(i => i.VariacaoId is null && i.ProdutoId is null)) return NaoEncontrado("Produto");
        var variacoes = await db.Variacoes.Include(v => v.Produto).Where(v => idsVariacao.Contains(v.Id)).ToDictionaryAsync(v => v.Id, ct);
        var produtos = await db.Produtos.Include(p => p.Variacoes).Where(p => idsProduto.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        if (variacoes.Count != idsVariacao.Count || produtos.Count != idsProduto.Count) return NaoEncontrado("Produto");
        var itens = r.Itens.Select(i => i.VariacaoId is { } vid
            ? new ItemNovo(variacoes[vid], i.Quantidade)
            : new ItemNovo(produtos[i.ProdutoId!.Value], i.Quantidade)).ToList();

        var situacao = await SituacaoDaLoja(db, cliente.LojaId, ct);
        var agora = DateTime.UtcNow;
        var venda = LerEnum<ModalidadeVenda>(r.Modalidade, "modalidade") == ModalidadeVenda.Consignado
            ? Venda.CriarConsignado(r.Id ?? Guid.CreateVersion7(), situacao, cliente, eu, agora, itens,
                LerData(r.PrevisaoAcerto, "data do acerto"))
            : Venda.Criar(r.Id ?? Guid.CreateVersion7(), situacao, cliente, eu, agora, itens, r.Entrada,
                LerEnum<FrequenciaParcelas>(r.Frequencia, "frequência"), r.QuantidadeParcelas, LerData(r.PrimeiroVencimento, "primeiro vencimento"));

        db.Vendas.Add(venda);
        db.MovimentosEstoque.AddRange(venda.GerarSaidasDeEstoque(await LocalDe(db, quem, ct))); // RN-11
        await db.SaveChangesAsync(ct);
        return Results.Ok(await VendaDto(db, venda.Id, ct));
    }

    private static async Task<IResult> Acertar(Guid id, AcertoReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var venda = await Leitura.VendasCompletas(db).FirstOrDefaultAsync(v => v.Id == id, ct);
        if (venda is null) return NaoEncontrado("Venda");
        var cliente = await db.Clientes.AsNoTracking().FirstAsync(c => c.Id == venda.ClienteId, ct);
        if (quem.EhVendedor() && cliente.VendedorId != quem.UsuarioId()) return Proibido("Este cliente é de outro vendedor.");

        var resultados = r.Itens.Select(i =>
        {
            var item = venda.Itens.FirstOrDefault(x => x.Id == i.ItemVendaId)
                ?? throw new RegraDeNegocioException("RN-20", "Item que não faz parte desta venda.");
            return new ResultadoItemAcerto(item, i.QuantidadeVendida, i.QuantidadeBrinde);
        }).ToList();

        var acerto = venda.Acertar(r.Id ?? Guid.CreateVersion7(), DateTime.UtcNow, quem.UsuarioId(), resultados, r.Desconto,
            Math.Max(1, r.QuantidadeParcelas), LerEnum<FrequenciaParcelas>(r.Frequencia, "frequência"));
        db.MovimentosEstoque.AddRange(acerto.GerarRetornos(await LocalDe(db, quem, ct))); // o devolvido volta
        await db.SaveChangesAsync(ct);
        return Results.Ok(await VendaDto(db, venda.Id, ct));
    }

    private static async Task<IResult> Receber(Guid id, PagamentoReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var parcela = await db.Parcelas.Include(p => p.Pagamentos).Include(p => p.Descontos).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (parcela is null) return NaoEncontrado("Parcela");
        var venda = await db.Vendas.AsNoTracking().FirstAsync(v => v.Id == parcela.VendaId, ct);
        var cliente = await db.Clientes.AsNoTracking().FirstAsync(c => c.Id == venda.ClienteId, ct);
        if (quem.EhVendedor() && cliente.VendedorId != quem.UsuarioId()) return Proibido("Este cliente é de outro vendedor.");
        if (r.Id is { } pid && parcela.Pagamentos.Any(p => p.Id == pid)) return Results.Ok(await VendaDto(db, venda.Id, ct)); // RN-42

        parcela.RegistrarPagamento(r.Id ?? Guid.CreateVersion7(), r.Valor, LerEnum<FormaPagamento>(r.Forma, "forma de pagamento"),
            DateTime.UtcNow, quem.UsuarioId(), r.FotoReciboUrl);
        await db.SaveChangesAsync(ct);
        return Results.Ok(await VendaDto(db, venda.Id, ct));
    }

    // ------------------------------------------------------------ Só o dono

    private static async Task<IResult> CriarProduto(ProdutoNovoReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var eu = await db.Usuarios.FirstAsync(u => u.Id == quem.UsuarioId(), ct);
        var nomeCategoria = string.IsNullOrWhiteSpace(r.Categoria) ? "Outros" : r.Categoria.Trim();
        var categoria = await db.Categorias.FirstOrDefaultAsync(c => c.Nome == nomeCategoria, ct);
        if (categoria is null)
        {
            categoria = new Categoria(eu.LojaId, nomeCategoria);
            db.Categorias.Add(categoria);
        }
        var produto = new Produto(eu.LojaId, r.Nome, r.Preco, eu.Id, categoria.Id, r.FotoUrl);
        db.Produtos.Add(produto);
        var deposito = await Deposito(db, ct);
        if (r.Variacoes is { Count: > 0 })
        {
            foreach (var vr in r.Variacoes)
            {
                var v = produto.AdicionarVariacao(vr.Cor, vr.Tamanho, vr.Codigo, vr.Preco, vr.FotoUrl);
                if (vr.Estoque > 0) db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(v, deposito, vr.Estoque, eu.Id));
            }
        }
        else if (r.Estoque > 0)
        {
            db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(produto.Padrao!, deposito, r.Estoque, eu.Id));
        }
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { produto.Id });
    }

    private static async Task<IResult> AlterarProduto(CobrancaDbContext db, Guid id, Action<Produto> mudar, CancellationToken ct)
    {
        var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (produto is null) return NaoEncontrado("Produto");
        mudar(produto);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>Nova cor/tamanho. Se o produto só tinha a padrão, ela vira esta (o estoque dela continua valendo).</summary>
    private static async Task<IResult> AdicionarVariacao(Guid id, VariacaoReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (produto is null) return NaoEncontrado("Produto");
        var antes = produto.Variacoes.Count;
        var v = produto.AdicionarVariacao(r.Cor, r.Tamanho, r.Codigo, r.Preco, r.FotoUrl);
        if (produto.Variacoes.Count > antes) db.Variacoes.Add(v);
        if (r.Estoque > 0) db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(v, await Deposito(db, ct), r.Estoque, quem.UsuarioId()));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new { v.Id });
    }

    private static async Task<IResult> AlterarVariacao(CobrancaDbContext db, Guid id, Action<Variacao> mudar, CancellationToken ct)
    {
        // As irmãs vêm junto para conferir se a cor/tamanho não se repete
        var variacao = await db.Variacoes.Include(v => v.Produto).ThenInclude(p => p.Variacoes).FirstOrDefaultAsync(v => v.Id == id, ct);
        if (variacao is null) return NaoEncontrado("Variação");
        mudar(variacao);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ComVariacao(CobrancaDbContext db, Guid id, Func<Variacao, Task<IResult>> acao, CancellationToken ct)
    {
        var variacao = await db.Variacoes.Include(v => v.Produto).FirstOrDefaultAsync(v => v.Id == id, ct);
        return variacao is null ? NaoEncontrado("Variação") : await acao(variacao);
    }

    private static async Task<IResult> ComPadrao(CobrancaDbContext db, Guid produtoId, Func<Variacao, Task<IResult>> acao, CancellationToken ct)
    {
        var produto = await db.Produtos.Include(p => p.Variacoes).FirstOrDefaultAsync(p => p.Id == produtoId, ct);
        if (produto is null) return NaoEncontrado("Produto");
        return produto.Padrao is { } padrao
            ? await acao(padrao)
            : Results.Problem(detail: "Este produto tem cores/tamanhos: escolha qual.", statusCode: 400);
    }

    /// <summary>Entrada (positivo) ou correção (negativo) no depósito.</summary>
    private static async Task<IResult> AjustarEstoque(Variacao variacao, EstoqueReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var deposito = await Deposito(db, ct);
        db.MovimentosEstoque.Add(r.Diferenca > 0
            ? MovimentoEstoque.Entrada(variacao, deposito, r.Diferenca, quem.UsuarioId())
            : MovimentoEstoque.Ajuste(variacao, deposito, r.Diferenca, quem.UsuarioId()));
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>RN-48: uma unidade do depósito vai para os avariados.</summary>
    private static async Task<IResult> RegistrarAvaria(Variacao variacao, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var avariados = await db.LocaisEstoque.FirstOrDefaultAsync(l => l.Tipo == TipoLocalEstoque.Avariados, ct);
        if (avariados is null)
        {
            avariados = LocalEstoque.Avariados(variacao.LojaId);
            db.LocaisEstoque.Add(avariados);
        }
        var (saida, entrada) = MovimentoEstoque.Avaria(variacao, await Deposito(db, ct), avariados, 1, quem.UsuarioId());
        db.MovimentosEstoque.AddRange(saida, entrada);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> AtivarUsuario(Guid id, AtivoReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null) return NaoEncontrado("Usuário");
        if (usuario.Id == quem.UsuarioId() && !r.Ativo) return Proibido("Você não pode desativar o seu próprio acesso.");
        if (r.Ativo) usuario.Reativar(); else usuario.Desativar(); // RN-07: o histórico fica
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> ConfigurarLoja(ConfigLojaReq r, CobrancaDbContext db, ClaimsPrincipal quem, CancellationToken ct)
    {
        var lojaId = await db.Usuarios.Where(u => u.Id == quem.UsuarioId()).Select(u => u.LojaId).FirstAsync(ct);
        var loja = await db.Lojas.FirstAsync(l => l.Id == lojaId, ct);
        loja.ConfigurarMultaEJuros(r.MultaEJurosAtivos ?? loja.MultaEJurosAtivos,
            r.PercentualMulta ?? loja.PercentualMulta, r.PercentualJurosMensal ?? loja.PercentualJurosMensal);
        if (r.MinutosPorVisita is { } m) loja.DefinirMinutosPorVisita(m);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>Senha provisória legível (sem 0/O, 1/l), para o dono trocar depois.</summary>
    internal static string SenhaProvisoria()
    {
        const string letras = "abcdefghjkmnpqrstuvwxyz23456789";
        return string.Concat(Enumerable.Range(0, 10).Select(_ => letras[RandomNumberGenerator.GetInt32(letras.Length)]));
    }
}
