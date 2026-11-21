using Cobranca.Api.Autenticacao;
using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Telas;

/// <summary>
/// Painel do administrador do sistema: todas as lojas e as mensalidades.
/// O admin não tem loja no token, então estas rotas leem as tabelas da plataforma
/// e, quando precisam de dados das lojas, ignoram o filtro por loja de propósito.
/// </summary>
public static class AdminEndpoints
{
    public static void Map(IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/telas/admin").WithTags("Administrador")
            .RequireAuthorization(p => p.RequireClaim(LoginEndpoints.ClaimPerfil, ConfiguracaoLogin.PerfilAdmin));
        admin.AddEndpointFilter(TelasEndpoints.TraduzirRegras);

        admin.MapGet("/dados", Dados);
        admin.MapPost("/lojas", CriarLoja);
        admin.MapPost("/lojas/{id:guid}/pagamento", RegistrarPagamento);
        admin.MapPut("/lojas/{id:guid}/situacao", MudarSituacao);
    }

    private static async Task<DadosAdminDto> Dados(CobrancaDbContext db, CancellationToken ct)
    {
        var hoje = Leitura.Hoje();
        var lojas = await db.Lojas.AsNoTracking().OrderBy(l => l.NomeFantasia).ToListAsync(ct);
        var planos = await db.Planos.AsNoTracking().ToDictionaryAsync(p => p.Id, ct);
        var assinaturas = await db.Assinaturas.Include(a => a.Mensalidades).ToListAsync(ct);

        var gerou = false;
        foreach (var a in assinaturas.Where(a => a.CanceladaEm is null))
            gerou |= Leitura.GerarMensalidadesDevidas(a, planos[a.PlanoId], hoje);
        if (gerou) await db.SaveChangesAsync(ct);

        // Só donos e vendedores (sem senha): o painel mostra o e-mail do dono e o tamanho da equipe
        var usuarios = await db.Usuarios.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);

        var lojasDto = lojas.Select(l =>
        {
            var a = assinaturas.Where(x => x.LojaId == l.Id).OrderBy(x => x.CanceladaEm != null).ThenByDescending(x => x.Inicio).FirstOrDefault();
            return Leitura.Loja(l, a, a is null ? null : planos[a.PlanoId], hoje);
        }).ToList();

        return new DadosAdminDto(Leitura.Data(hoje), lojasDto, usuarios.Select(Leitura.Usuario).ToList());
    }

    /// <summary>Cria a loja, a assinatura (começa em teste) e o dono, com uma senha provisória.</summary>
    private static async Task<IResult> CriarLoja(LojaNovaReq r, CobrancaDbContext db, CancellationToken ct)
    {
        var email = (r.DonoEmail ?? "").Trim().ToLowerInvariant();
        if (await db.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email, ct))
            return Results.Problem(detail: "Já existe uma conta com este e-mail.", statusCode: 409);

        // "Guarulhos — SP" ou "Guarulhos - SP"
        var partes = (r.Cidade ?? "").Split(['—', '-'], 2, StringSplitOptions.TrimEntries);
        var cidade = partes[0];
        var uf = partes.Length > 1 && partes[1].Length == 2 ? partes[1] : "SP";

        var plano = await db.Planos.FirstOrDefaultAsync(p => p.ValorMensal == r.ValorMensalidade && p.Ativo, ct);
        if (plano is null)
        {
            plano = new Plano($"Plano {r.ValorMensalidade:0.00}", r.ValorMensalidade);
            db.Planos.Add(plano);
        }

        var hoje = Leitura.Hoje();
        // Sem CNPJ no formulário ainda: guarda um identificador provisório único.
        var loja = new Loja(r.Nome, Guid.NewGuid().ToString("N")[..14], cidade, uf, DateTime.UtcNow);
        db.Lojas.Add(loja);
        db.Assinaturas.Add(new Assinatura(loja.Id, plano.Id, hoje, Math.Max(0, r.DiasDeTeste), Math.Min(28, Math.Max(1, hoje.Day))));

        var senha = TelasEndpoints.SenhaProvisoria();
        db.Usuarios.Add(new Usuario(loja.Id, r.DonoNome, email, Senhas.GerarHash(senha), PerfilUsuario.Dono));
        db.LocaisEstoque.Add(LocalEstoque.Deposito(loja.Id));
        db.LocaisEstoque.Add(LocalEstoque.Avariados(loja.Id));
        await db.SaveChangesAsync(ct);
        return Results.Ok(new LojaCriadaDto(loja.Id, email, senha));
    }

    /// <summary>Paga a mensalidade mais antiga em aberto (ou, se estiver tudo pago, adianta a do mês seguinte).</summary>
    private static async Task<IResult> RegistrarPagamento(Guid id, CobrancaDbContext db, CancellationToken ct)
    {
        var (a, plano) = await Leitura.AssinaturaAtual(db, id, ct);
        if (a is null || plano is null || a.CanceladaEm.HasValue)
            return Results.Problem(detail: "Esta loja não tem assinatura ativa.", statusCode: 400);
        var hoje = Leitura.Hoje();
        Leitura.GerarMensalidadesDevidas(a, plano, hoje);

        var mensalidade = a.Mensalidades.Where(m => m.PagaEm is null).OrderBy(m => m.Vencimento).FirstOrDefault();
        if (mensalidade is null)
        {
            var ultima = a.Mensalidades.OrderByDescending(m => m.Competencia).FirstOrDefault()?.Competencia
                         ?? new DateOnly(a.FimTeste.Year, a.FimTeste.Month, 1);
            var proxima = ultima.AddMonths(1);
            mensalidade = a.GerarMensalidade(proxima.Year, proxima.Month, plano.ValorMensal);
        }
        mensalidade.RegistrarPagamento(hoje);
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }

    /// <summary>
    /// A situação é calculada (3ª forma normal). Daqui só dá para cancelar ou reativar;
    /// "em dia" e "atrasada" dependem das mensalidades, e "em teste" do período de teste.
    /// </summary>
    private static async Task<IResult> MudarSituacao(Guid id, SituacaoReq r, CobrancaDbContext db, CancellationToken ct)
    {
        var (a, plano) = await Leitura.AssinaturaAtual(db, id, ct);
        if (a is null || plano is null) return Results.Problem(detail: "Loja sem assinatura.", statusCode: 404);

        switch (r.Situacao)
        {
            case nameof(SituacaoAssinatura.Cancelada):
                a.Cancelar(DateTime.UtcNow);
                break;
            case nameof(SituacaoAssinatura.Ativa) when a.CanceladaEm.HasValue:
                var hoje = Leitura.Hoje();
                db.Assinaturas.Add(new Assinatura(id, plano.Id, hoje, 0, a.DiaVencimento));
                break;
            default:
                throw new RegraDeNegocioException("RN-03",
                    "Esta situação é calculada pelas mensalidades. Para deixar em dia, registre o pagamento.");
        }
        await db.SaveChangesAsync(ct);
        return Results.NoContent();
    }
}
