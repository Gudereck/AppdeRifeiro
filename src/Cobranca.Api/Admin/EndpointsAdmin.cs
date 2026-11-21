using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Api.Usuarios;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Admin;

public record PlanoDto(Guid Id, string Nome, decimal ValorMensal, bool Ativo);
public record NovoPlano(string? Nome, decimal ValorMensal);

public record MensalidadeDto(Guid Id, DateOnly Competencia, DateOnly Vencimento, decimal Valor, DateOnly? PagaEm, bool Atrasada);

/// <summary>Loja vista pelo administrador do sistema, com a assinatura (RN-03).</summary>
public record LojaAdminDto(Guid Id, string NomeFantasia, string Documento, string? Telefone, string Cidade, string UF, DateTime CriadaEm,
    string Situacao, Guid? AssinaturaId, string? Plano, decimal? ValorMensal, DateOnly? FimTeste, int? DiaVencimento,
    DateOnly? ProximoVencimento, DateOnly? UltimoPagamento, int MensalidadesAtrasadas, DateTime? CanceladaEm, string? DonoEmail);

public record LojaDetalheDto(LojaAdminDto Loja, List<MensalidadeDto> Mensalidades);

public record DonoNovo(string? Nome, string? Email, string? Senha);
public record NovaLoja(string? NomeFantasia, string? Documento, string? Telefone, string? Cidade, string? UF,
    Guid PlanoId, int? DiasDeTeste, int DiaVencimento, DonoNovo? Dono);
public record PedidoMensalidade(int Ano, int Mes);
public record PedidoPagamentoMensalidade(DateOnly? Data);

/// <summary>Rotas do administrador do sistema. O grupo inteiro exige o perfil Admin.</summary>
public static class EndpointsAdmin
{
    public static void MapAdmin(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/admin").WithTags("Administração").RequireAuthorization(Politicas.Admin);
        g.MapGet("/planos", async (CobrancaDbContext db) =>
            Results.Ok(await db.Planos.AsNoTracking().OrderBy(p => p.ValorMensal).Select(p => new PlanoDto(p.Id, p.Nome, p.ValorMensal, p.Ativo)).ToListAsync()));
        g.MapPost("/planos", CriarPlano);
        g.MapGet("/lojas", Lojas);
        g.MapGet("/lojas/{id:guid}", Loja);
        g.MapPost("/lojas", CriarLoja);
        g.MapPost("/lojas/{id:guid}/mensalidades", GerarMensalidade);
        g.MapPost("/lojas/{id:guid}/cancelar", Cancelar);
        g.MapPost("/mensalidades/{id:guid}/pagamento", PagarMensalidade);
    }

    private static async Task<IResult> CriarPlano(NovoPlano n, CobrancaDbContext db)
    {
        if (string.IsNullOrWhiteSpace(n.Nome)) return Erro.Regra("Informe o nome do plano.");
        if (decimal.Round(n.ValorMensal, 2) != n.ValorMensal) return Erro.Regra("O valor tem no máximo 2 casas decimais.");
        var plano = new Plano(n.Nome, n.ValorMensal);
        db.Planos.Add(plano);
        await db.SaveChangesAsync();
        return Results.Created($"/admin/planos/{plano.Id}", new PlanoDto(plano.Id, plano.Nome, plano.ValorMensal, plano.Ativo));
    }

    /// <summary>Todas as lojas e a situação da assinatura de cada uma (RN-03).</summary>
    private static async Task<IResult> Lojas(CobrancaDbContext db, TimeProvider relogio)
    {
        var lojas = await db.Lojas.AsNoTracking().OrderBy(l => l.NomeFantasia).ToListAsync();
        return Results.Ok(await Montar(db, lojas, relogio.Hoje()));
    }

    private static async Task<IResult> Loja(Guid id, CobrancaDbContext db, TimeProvider relogio)
    {
        var loja = await db.Lojas.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id);
        if (loja is null) return Erro.NaoEncontrado("Loja");
        var hoje = relogio.Hoje();
        var assinatura = await AssinaturaAtual(db, id);
        return Results.Ok(new LojaDetalheDto((await Montar(db, [loja], hoje))[0],
            assinatura?.Mensalidades.OrderByDescending(m => m.Competencia)
                .Select(m => new MensalidadeDto(m.Id, m.Competencia, m.Vencimento, m.Valor, m.PagaEm, m.EstaAtrasada(hoje))).ToList() ?? []));
    }

    /// <summary>
    /// Cria a loja já com o dono e a assinatura (começa em teste, RN-03), o depósito, a área de avariados
    /// e as categorias de despesa padrão. Tudo numa gravação só.
    /// </summary>
    private static async Task<IResult> CriarLoja(NovaLoja n, CobrancaDbContext db, ConfiguracaoLogin login, TimeProvider relogio)
    {
        if (n.Dono is null || string.IsNullOrWhiteSpace(n.Dono.Nome)) return Erro.Regra("Informe o nome do dono da loja.");
        if (string.IsNullOrWhiteSpace(n.Cidade) || n.UF?.Trim().Length != 2) return Erro.Regra("Informe a cidade e a UF (2 letras).");
        var documento = new string((n.Documento ?? "").Where(char.IsDigit).ToArray());
        if (documento.Length is not (11 or 14)) return Erro.Regra("O documento é um CPF (11 dígitos) ou CNPJ (14 dígitos).");
        if (await db.Lojas.AnyAsync(l => l.Documento == documento)) return Erro.Conflito("Já existe uma loja com este documento.");
        var plano = await db.Planos.FirstOrDefaultAsync(p => p.Id == n.PlanoId && p.Ativo);
        if (plano is null) return Erro.Regra("Plano não encontrado.");
        if (EndpointsUsuarios.ValidarSenha(n.Dono.Senha) is { } erroSenha) return Erro.Regra(erroSenha);
        var email = (n.Dono.Email ?? "").Trim().ToLowerInvariant();
        if (await EndpointsUsuarios.ValidarEmail(email, db, login) is { } erroEmail) return erroEmail;

        var agora = relogio.GetUtcNow().UtcDateTime;
        var loja = new Loja(n.NomeFantasia ?? "", documento, n.Cidade, n.UF, agora);
        if (!string.IsNullOrWhiteSpace(n.Telefone)) typeof(Loja).GetProperty(nameof(Domain.Entidades.Loja.Telefone))!.SetValue(loja, n.Telefone.Trim());
        db.Lojas.Add(loja);
        db.Assinaturas.Add(new Assinatura(loja.Id, plano.Id, relogio.Hoje(), Math.Max(0, n.DiasDeTeste ?? 14), n.DiaVencimento));
        db.Usuarios.Add(new Usuario(loja.Id, n.Dono.Nome, email, Senhas.GerarHash(n.Dono.Senha!), PerfilUsuario.Dono));
        db.LocaisEstoque.AddRange(LocalEstoque.Deposito(loja.Id), LocalEstoque.Avariados(loja.Id));
        db.CategoriasDespesa.AddRange(new[] { "Combustível", "Alimentação", "Manutenção", "Outros" }.Select(c => new CategoriaDespesa(loja.Id, c)));
        await db.SaveChangesAsync();
        return Results.Created($"/admin/lojas/{loja.Id}", (await Montar(db, [loja], relogio.Hoje()))[0]);
    }

    /// <summary>Gera a cobrança do mês. O valor é o do plano agora e não muda depois.</summary>
    private static async Task<IResult> GerarMensalidade(Guid id, PedidoMensalidade p, CobrancaDbContext db)
    {
        if (p.Mes is < 1 or > 12 || p.Ano is < 2020 or > 2100) return Erro.Regra("Mês ou ano inválido.");
        var assinatura = await AssinaturaAtual(db, id, rastrear: true);
        if (assinatura is null || assinatura.CanceladaEm.HasValue) return Erro.Regra("A loja não tem assinatura ativa.");
        var plano = await db.Planos.FirstAsync(x => x.Id == assinatura.PlanoId);
        var mensalidade = assinatura.GerarMensalidade(p.Ano, p.Mes, plano.ValorMensal);
        db.Novos(mensalidade);
        await db.SaveChangesAsync();
        return Results.Created($"/admin/mensalidades/{mensalidade.Id}",
            new MensalidadeDto(mensalidade.Id, mensalidade.Competencia, mensalidade.Vencimento, mensalidade.Valor, mensalidade.PagaEm, false));
    }

    private static async Task<IResult> PagarMensalidade(Guid id, PedidoPagamentoMensalidade p, CobrancaDbContext db, TimeProvider relogio)
    {
        var mensalidade = await db.Mensalidades.FirstOrDefaultAsync(m => m.Id == id);
        if (mensalidade is null) return Erro.NaoEncontrado("Mensalidade");
        var hoje = relogio.Hoje();
        if (p.Data > hoje) return Erro.Regra("A data do pagamento não pode estar no futuro.");
        mensalidade.RegistrarPagamento(p.Data ?? hoje);
        await db.SaveChangesAsync();
        return Results.Ok(new MensalidadeDto(mensalidade.Id, mensalidade.Competencia, mensalidade.Vencimento, mensalidade.Valor,
            mensalidade.PagaEm, mensalidade.EstaAtrasada(hoje)));
    }

    /// <summary>RN-05: loja cancelada não entra mais; quem estiver logado perde a sessão na hora.</summary>
    private static async Task<IResult> Cancelar(Guid id, CobrancaDbContext db, TimeProvider relogio)
    {
        var assinatura = await AssinaturaAtual(db, id, rastrear: true);
        if (assinatura is null) return Erro.Regra("A loja não tem assinatura.");
        assinatura.Cancelar(relogio.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync();
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == id);
        return Results.Ok((await Montar(db, [loja], relogio.Hoje()))[0]);
    }

    private static Task<Assinatura?> AssinaturaAtual(CobrancaDbContext db, Guid lojaId, bool rastrear = false)
    {
        var q = db.Assinaturas.Include(a => a.Mensalidades).Where(a => a.LojaId == lojaId);
        if (!rastrear) q = q.AsNoTracking();
        return q.OrderByDescending(a => a.Inicio).FirstOrDefaultAsync();
    }

    private static async Task<List<LojaAdminDto>> Montar(CobrancaDbContext db, IReadOnlyList<Loja> lojas, DateOnly hoje)
    {
        var ids = lojas.Select(l => l.Id).ToList();
        var assinaturas = (await db.Assinaturas.AsNoTracking().Include(a => a.Mensalidades).Where(a => ids.Contains(a.LojaId)).ToListAsync())
            .GroupBy(a => a.LojaId).ToDictionary(g => g.Key, g => g.OrderByDescending(a => a.Inicio).First());
        var planos = await db.Planos.AsNoTracking().ToDictionaryAsync(p => p.Id);
        // O administrador não tem loja: a busca dos donos ignora o filtro por loja de propósito.
        var donos = (await db.Usuarios.IgnoreQueryFilters().AsNoTracking()
                .Where(u => ids.Contains(u.LojaId) && u.Perfil == PerfilUsuario.Dono).OrderBy(u => u.CriadoEm).ToListAsync())
            .GroupBy(u => u.LojaId).ToDictionary(g => g.Key, g => g.First().Email);

        return lojas.Select(l =>
        {
            var a = assinaturas.GetValueOrDefault(l.Id);
            var plano = a is null ? null : planos.GetValueOrDefault(a.PlanoId);
            return new LojaAdminDto(l.Id, l.NomeFantasia, l.Documento, l.Telefone, l.Cidade, l.UF, l.CriadaEm,
                a?.Situacao(hoje).ToString() ?? "SemAssinatura", a?.Id, plano?.Nome, plano?.ValorMensal, a?.FimTeste, a?.DiaVencimento,
                a?.Mensalidades.Where(m => m.PagaEm is null).Min(m => (DateOnly?)m.Vencimento), a?.Mensalidades.Max(m => m.PagaEm),
                a?.Mensalidades.Count(m => m.EstaAtrasada(hoje)) ?? 0, a?.CanceladaEm, donos.GetValueOrDefault(l.Id));
        }).ToList();
    }
}
