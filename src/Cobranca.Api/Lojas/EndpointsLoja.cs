using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Lojas;

public record AssinaturaDaLoja(string Plano, decimal ValorMensal, DateOnly Inicio, DateOnly FimTeste, int DiaVencimento,
    DateOnly? ProximoVencimento, DateOnly? UltimoPagamento);

public record LojaDto(Guid Id, string NomeFantasia, string Documento, string? Telefone, string Cidade, string UF, DateTime CriadaEm,
    bool MultaEJurosAtivos, decimal PercentualMulta, decimal PercentualJurosMensal, int MinutosPorVisita, string? ChavePix,
    SituacaoAssinatura? SituacaoAssinatura, bool PermiteVendas, AssinaturaDaLoja? Assinatura);

public record ConfiguracoesLoja(bool MultaEJurosAtivos, decimal PercentualMulta, decimal PercentualJurosMensal, int MinutosPorVisita, string? ChavePix);

public static class EndpointsLoja
{
    public static void MapLoja(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/loja").WithTags("Loja");
        g.MapGet("", Obter);
        g.MapPut("/configuracoes", Configurar).RequireAuthorization(Politicas.Dono);
    }

    /// <summary>Dados da loja, configurações (RN-29 a RN-31, RN-36) e situação da assinatura (RN-03).</summary>
    private static async Task<IResult> Obter(Sessao eu, CobrancaDbContext db, TimeProvider relogio) =>
        Results.Ok(await Montar(db, eu.LojaId, relogio.Hoje()));

    private static async Task<IResult> Configurar(ConfiguracoesLoja c, Sessao eu, CobrancaDbContext db, TimeProvider relogio)
    {
        var loja = await db.Lojas.FirstAsync(l => l.Id == eu.LojaId);
        loja.ConfigurarMultaEJuros(c.MultaEJurosAtivos, c.PercentualMulta, c.PercentualJurosMensal);
        loja.DefinirMinutosPorVisita(c.MinutosPorVisita);
        loja.DefinirChavePix(c.ChavePix);
        await db.SaveChangesAsync();
        return Results.Ok(await Montar(db, eu.LojaId, relogio.Hoje()));
    }

    internal static async Task<LojaDto> Montar(CobrancaDbContext db, Guid lojaId, DateOnly hoje)
    {
        var loja = await db.Lojas.AsNoTracking().FirstAsync(l => l.Id == lojaId);
        var assinatura = await db.Assinaturas.AsNoTracking().Include(a => a.Mensalidades)
            .Where(a => a.LojaId == lojaId).OrderByDescending(a => a.Inicio).FirstOrDefaultAsync();
        AssinaturaDaLoja? resumo = null;
        if (assinatura is not null)
        {
            var plano = await db.Planos.AsNoTracking().FirstAsync(p => p.Id == assinatura.PlanoId);
            resumo = new AssinaturaDaLoja(plano.Nome, plano.ValorMensal, assinatura.Inicio, assinatura.FimTeste, assinatura.DiaVencimento,
                assinatura.Mensalidades.Where(m => m.PagaEm is null).Min(m => (DateOnly?)m.Vencimento),
                assinatura.Mensalidades.Max(m => m.PagaEm));
        }
        var situacao = assinatura?.Situacao(hoje);
        return new LojaDto(loja.Id, loja.NomeFantasia, loja.Documento, loja.Telefone, loja.Cidade, loja.UF, loja.CriadaEm,
            loja.MultaEJurosAtivos, loja.PercentualMulta, loja.PercentualJurosMensal, loja.MinutosPorVisita, loja.ChavePix,
            situacao, Domain.Entidades.Assinatura.PermiteVendas(SituacaoDaLoja.ParaVendas(situacao)), resumo);
    }
}
