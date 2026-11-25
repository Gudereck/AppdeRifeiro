using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Endpoints;

public record MensalidadeResposta(Guid Id, DateOnly Competencia, DateOnly Vencimento, decimal Valor, DateOnly? PagaEm, bool Atrasada);

public record AdminLojaResposta(
    Guid Id, string NomeFantasia, string Cidade, string UF, string Documento, string? Telefone, DateTime CriadaEm,
    SituacaoAssinatura Situacao, decimal ValorMensal, int DiaVencimento, DateOnly FimTeste, DateTime? CanceladaEm,
    MensalidadeResposta? ProximaMensalidade, int MensalidadesEmAtraso, decimal ValorEmAtraso, DateOnly? UltimoPagamento,
    Guid? DonoId, string? DonoNome, string? DonoEmail, int Vendedores);

/// <summary>A senha inicial só vem preenchida quando o sistema a gerou: mostrada uma vez, para passar ao dono.</summary>
public record LojaCriadaResposta(AdminLojaResposta Loja, string DonoEmail, string? SenhaGerada);
public record DadosLojaPedido(string NomeFantasia, string Documento, string Cidade, string UF, string? Telefone);
public record DadosDonoPedido(string Nome, string Email);
public record SenhaNovaResposta(string Email, string Senha);

public record PagamentoMensalidadePedido(DateOnly? PagaEm);
public record ValorPlanoPedido(decimal ValorMensal);

/// <summary>
/// Administrador do sistema: lojas e mensalidades (cobrança manual: você recebe por Pix ou boleto e registra aqui).
/// Não dá acesso aos dados de dentro das lojas (clientes, vendas).
/// </summary>
public static class AdminEndpoints
{
    public static void Mapear(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/admin").RequireAuthorization(Politicas.Admin).WithTags("Administração");

        g.MapGet("/lojas", async (CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            await Mensalidades.GerarAsync(db, relogio.Hoje, ct); // garante o mês corrente mesmo antes do serviço rodar
            return Results.Ok(await ListarAsync(db, relogio.Hoje, null, ct));
        });

        // Nova loja com o dono e o plano. Sem senha, o sistema gera uma fácil de ditar.
        g.MapPost("/lojas", async (NovaLoja pedido, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            if (pedido.DiaVencimento is { } dia && dia is < 1 or > 28)
                return Respostas.Regra("RN-03", "O dia de vencimento vai de 1 a 28.");
            var criada = await CadastroDeLojas.CriarAsync(db, pedido, relogio.Agora, relogio.Hoje, ct);
            var loja = (await ListarAsync(db, relogio.Hoje, criada.Loja.Id, ct))[0];
            return Results.Created($"/admin/lojas/{loja.Id}",
                new LojaCriadaResposta(loja, criada.Dono.Email, criada.SenhaGerada ? criada.SenhaInicial : null));
        });

        g.MapPut("/lojas/{id:guid}", async (Guid id, DadosLojaPedido pedido, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            var loja = await db.Lojas.FirstOrDefaultAsync(l => l.Id == id, ct);
            if (loja is null) return Respostas.NaoEncontrado("Loja");
            await CadastroDeLojas.ExigirDocumentoLivreAsync(db, pedido.Documento, id, ct);
            loja.AlterarDados(pedido.NomeFantasia ?? "", pedido.Documento ?? "", pedido.Cidade ?? "", pedido.UF ?? "", pedido.Telefone);
            await db.SaveChangesAsync(ct);
            return Results.Ok((await ListarAsync(db, relogio.Hoje, id, ct))[0]);
        });

        // Corrigir nome ou e-mail do dono. O e-mail é o login dele.
        g.MapPut("/lojas/{id:guid}/dono", async (Guid id, DadosDonoPedido pedido, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            var dono = await db.Usuarios.IgnoreQueryFilters()
                .Where(u => u.LojaId == id && u.Perfil == PerfilUsuario.Dono).OrderBy(u => u.CriadoEm).FirstOrDefaultAsync(ct);
            if (dono is null) return Respostas.NaoEncontrado("Dono da loja");
            var email = (pedido.Email ?? "").Trim().ToLowerInvariant();
            await CadastroDeLojas.ExigirEmailLivreAsync(db, email, dono.Id, ct);
            dono.AlterarIdentificacao(pedido.Nome ?? "", email);
            await db.SaveChangesAsync(ct);
            return Results.Ok((await ListarAsync(db, relogio.Hoje, id, ct))[0]);
        });

        // O dono esqueceu a senha (e o e-mail não chegou): gera uma nova, mostrada uma vez para passar a ele.
        g.MapPost("/lojas/{id:guid}/dono/senha", async (Guid id, CobrancaDbContext db, CancellationToken ct) =>
        {
            var dono = await db.Usuarios.IgnoreQueryFilters()
                .Where(u => u.LojaId == id && u.Perfil == PerfilUsuario.Dono).OrderBy(u => u.CriadoEm).FirstOrDefaultAsync(ct);
            if (dono is null) return Respostas.NaoEncontrado("Dono da loja");
            var senha = CadastroDeLojas.GerarSenha();
            dono.AlterarSenha(Senhas.GerarHash(senha));
            await db.SaveChangesAsync(ct);
            return Results.Ok(new SenhaNovaResposta(dono.Email, senha));
        });

        g.MapGet("/lojas/{id:guid}/mensalidades", async (Guid id, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            var assinatura = await AssinaturaDaLojaAsync(db, id, ct);
            if (assinatura is null) return Respostas.NaoEncontrado("Loja");
            return Results.Ok(assinatura.Mensalidades.OrderByDescending(m => m.Competencia).Select(m => Mensalidade(m, relogio.Hoje)));
        });

        // Recebeu a mensalidade (Pix, boleto, dinheiro): registra. Sem data, vale hoje.
        g.MapPost("/mensalidades/{id:guid}/pagamento", (Guid id, PagamentoMensalidadePedido pedido, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
            AlterarMensalidade(db, relogio, id, m =>
            {
                var data = pedido.PagaEm ?? relogio.Hoje;
                return data > relogio.Hoje ? "A data do pagamento está no futuro." : Pagar(m, data);
            }, ct));

        // Registrou por engano.
        g.MapDelete("/mensalidades/{id:guid}/pagamento", (Guid id, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
            AlterarMensalidade(db, relogio, id, m => { m.DesfazerPagamento(); return null; }, ct));

        // RN-05: cancelada, ninguém da loja entra. Os dados ficam guardados.
        g.MapPost("/lojas/{id:guid}/cancelar", (Guid id, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
            AlterarAssinatura(db, relogio, id, a => a.Cancelar(relogio.Agora), ct));

        g.MapPost("/lojas/{id:guid}/reativar", (Guid id, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
            AlterarAssinatura(db, relogio, id, a => a.Reativar(relogio.Hoje), ct));

        // Valor da mensalidade desta loja, a partir da próxima gerada (as já geradas não mudam).
        g.MapPut("/lojas/{id:guid}/plano", async (Guid id, ValorPlanoPedido pedido, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            if (pedido.ValorMensal < 0 || decimal.Round(pedido.ValorMensal, 2) != pedido.ValorMensal)
                return Respostas.Regra("RN-03", "Informe um valor de mensalidade válido (zero ou mais, até 2 casas).");
            var plano = await CadastroDeLojas.PlanoComValorAsync(db, pedido.ValorMensal, ct);
            return await AlterarAssinatura(db, relogio, id, a => a.TrocarPlano(plano.Id), ct);
        });
    }

    private static string? Pagar(Mensalidade m, DateOnly data)
    {
        if (m.PagaEm.HasValue) return "Esta mensalidade já está paga.";
        m.RegistrarPagamento(data);
        return null;
    }

    private static async Task<IResult> AlterarMensalidade(CobrancaDbContext db, Relogio relogio, Guid id, Func<Mensalidade, string?> alterar, CancellationToken ct)
    {
        var mensalidade = await db.Mensalidades.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (mensalidade is null) return Respostas.NaoEncontrado("Mensalidade");
        if (alterar(mensalidade) is { } erro) return Respostas.Regra("RN-03", erro);
        await db.SaveChangesAsync(ct);
        var lojaId = await db.Assinaturas.Where(a => a.Id == mensalidade.AssinaturaId).Select(a => a.LojaId).FirstAsync(ct);
        return Results.Ok((await ListarAsync(db, relogio.Hoje, lojaId, ct))[0]);
    }

    private static async Task<IResult> AlterarAssinatura(CobrancaDbContext db, Relogio relogio, Guid lojaId, Action<Assinatura> alterar, CancellationToken ct)
    {
        var assinatura = await AssinaturaDaLojaAsync(db, lojaId, ct);
        if (assinatura is null) return Respostas.NaoEncontrado("Loja");
        alterar(assinatura);
        await db.SaveChangesAsync(ct);
        await Mensalidades.GerarAsync(db, relogio.Hoje, ct); // reativada: já cobra o mês
        return Results.Ok((await ListarAsync(db, relogio.Hoje, lojaId, ct))[0]);
    }

    /// <summary>A assinatura aberta da loja, ou a mais recente se todas foram canceladas.</summary>
    private static Task<Assinatura?> AssinaturaDaLojaAsync(CobrancaDbContext db, Guid lojaId, CancellationToken ct) =>
        db.Assinaturas.Include(a => a.Mensalidades)
            .Where(a => a.LojaId == lojaId)
            .OrderBy(a => a.CanceladaEm != null).ThenByDescending(a => a.Inicio)
            .FirstOrDefaultAsync(ct);

    private static MensalidadeResposta Mensalidade(Mensalidade m, DateOnly hoje) =>
        new(m.Id, m.Competencia, m.Vencimento, m.Valor, m.PagaEm, m.EstaAtrasada(hoje));

    private static async Task<List<AdminLojaResposta>> ListarAsync(CobrancaDbContext db, DateOnly hoje, Guid? soDaLoja, CancellationToken ct)
    {
        var lojas = await db.Lojas.AsNoTracking().Where(l => soDaLoja == null || l.Id == soDaLoja).OrderBy(l => l.NomeFantasia).ToListAsync(ct);
        var ids = lojas.Select(l => l.Id).ToList();
        var assinaturas = (await db.Assinaturas.AsNoTracking().Include(a => a.Mensalidades).Where(a => ids.Contains(a.LojaId)).ToListAsync(ct))
            .GroupBy(a => a.LojaId)
            .ToDictionary(g => g.Key, g => g.OrderBy(a => a.CanceladaEm != null).ThenByDescending(a => a.Inicio).First());
        var valores = await db.Planos.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.ValorMensal, ct);
        // O administrador não tem loja: lê as equipes sem o filtro por loja.
        var equipes = await db.Usuarios.IgnoreQueryFilters().AsNoTracking().Where(u => ids.Contains(u.LojaId)).ToListAsync(ct);

        return lojas.Select(l =>
        {
            var a = assinaturas.GetValueOrDefault(l.Id);
            var abertas = a?.Mensalidades.Where(m => m.PagaEm is null).OrderBy(m => m.Vencimento).ToList() ?? [];
            var atrasadas = abertas.Where(m => m.EstaAtrasada(hoje)).ToList();
            var dono = equipes.Where(u => u.LojaId == l.Id && u.Perfil == PerfilUsuario.Dono).OrderBy(u => u.CriadoEm).FirstOrDefault();
            return new AdminLojaResposta(
                l.Id, l.NomeFantasia, l.Cidade, l.UF, l.Documento, l.Telefone, l.CriadaEm,
                a?.Situacao(hoje) ?? SituacaoAssinatura.Cancelada,
                a is null ? 0 : valores.GetValueOrDefault(a.PlanoId), a?.DiaVencimento ?? 0, a?.FimTeste ?? default, a?.CanceladaEm,
                abertas.Count > 0 ? Mensalidade(abertas[0], hoje) : null,
                atrasadas.Count, atrasadas.Sum(m => m.Valor),
                a?.Mensalidades.Where(m => m.PagaEm.HasValue).Max(m => m.PagaEm),
                dono?.Id, dono?.Nome, dono?.Email,
                equipes.Count(u => u.LojaId == l.Id && u.Perfil == PerfilUsuario.Vendedor && u.Ativo));
        }).ToList();
    }
}
