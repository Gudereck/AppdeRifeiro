using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Endpoints;

public record VendedorPedido(string Nome, string Email, string Senha);
public record ExpedientePedido(TimeOnly InicioExpediente, TimeOnly FimExpediente, double? PartidaLatitude, double? PartidaLongitude, string? PartidaEndereco);
public record NovaSenhaPedido(string NovaSenha);
public record ConfiguracaoLojaPedido(bool MultaEJurosAtivos, decimal PercentualMulta, decimal PercentualJurosMensal, int MinutosPorVisita);

/// <summary>Seção 2 (equipe) e configurações da loja. Só o dono.</summary>
public static class EquipeEndpoints
{
    public static void Mapear(IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("").RequireAuthorization(Politicas.Dono).WithTags("Equipe e loja");

        g.MapGet("/usuarios", async (CobrancaDbContext db, CancellationToken ct) =>
            Results.Ok((await db.Usuarios.AsNoTracking().OrderBy(u => u.Nome).ToListAsync(ct)).Select(UsuarioResposta.De)));

        g.MapPost("/usuarios", async (VendedorPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            var email = (pedido.Email ?? "").Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(pedido.Nome) || !email.Contains('@'))
                return Respostas.Regra("RN-06", "Informe nome e e-mail válidos.");
            if ((pedido.Senha ?? "").Length < Senhas.TamanhoMinimo)
                return Respostas.Regra("RN-06", $"A senha precisa ter pelo menos {Senhas.TamanhoMinimo} caracteres.");
            // O e-mail é único no sistema todo (o login não pede a loja), por isso ignora o filtro de loja.
            if (await db.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email, ct))
                return Results.Problem(title: "Este e-mail já está em uso.", statusCode: StatusCodes.Status409Conflict);

            var vendedor = new Usuario(eu.LojaId, pedido.Nome, email, Senhas.GerarHash(pedido.Senha!), PerfilUsuario.Vendedor);
            db.Usuarios.Add(vendedor);
            await db.SaveChangesAsync(ct);
            return Results.Created($"/usuarios/{vendedor.Id}", UsuarioResposta.De(vendedor));
        });

        // RN-35: expediente e ponto de partida usados na rota.
        g.MapPut("/usuarios/{id:guid}/expediente", (Guid id, ExpedientePedido pedido, CobrancaDbContext db, CancellationToken ct) =>
            AlterarUsuario(db, id, u =>
            {
                u.DefinirExpediente(pedido.InicioExpediente, pedido.FimExpediente);
                if (pedido.PartidaLatitude is { } lat && pedido.PartidaLongitude is { } lng)
                    u.DefinirPartida(lat, lng, pedido.PartidaEndereco);
            }, ct));

        // O vendedor esqueceu a senha e não tem e-mail à mão: o dono define uma nova e passa para ele.
        g.MapPost("/usuarios/{id:guid}/senha", async (Guid id, NovaSenhaPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (id == eu.Id) return Respostas.Regra("RN-06", "Para trocar a sua própria senha, use \"Minha conta\".");
            if (AutenticacaoEndpoints.ValidarNova(pedido.NovaSenha) is { } invalida) return invalida;
            return await AlterarUsuario(db, id, u => u.AlterarSenha(Senhas.GerarHash(pedido.NovaSenha)), ct);
        });

        // RN-07: desativado não loga, mas o histórico fica. O dono não desativa a si mesmo.
        g.MapPost("/usuarios/{id:guid}/desativar", (Guid id, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
            id == eu.Id
                ? Task.FromResult(Respostas.Regra("RN-07", "Você não pode desativar o próprio usuário."))
                : AlterarUsuario(db, id, u => u.Desativar(), ct));
        g.MapPost("/usuarios/{id:guid}/reativar", (Guid id, CobrancaDbContext db, CancellationToken ct) =>
            AlterarUsuario(db, id, u => u.Reativar(), ct));

        // RN-29 a RN-31 e RN-36.
        g.MapPut("/loja/configuracoes", async (ConfiguracaoLojaPedido pedido, UsuarioLogado eu, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            var loja = await db.Lojas.FirstAsync(l => l.Id == eu.LojaId, ct);
            loja.ConfigurarMultaEJuros(pedido.MultaEJurosAtivos, pedido.PercentualMulta, pedido.PercentualJurosMensal);
            loja.DefinirMinutosPorVisita(pedido.MinutosPorVisita);
            await db.SaveChangesAsync(ct);
            return Results.Ok(LojaResposta.De(loja, await Consultas.SituacaoDaLojaAsync(db, loja.Id, relogio.Hoje, ct)));
        });
    }

    private static async Task<IResult> AlterarUsuario(CobrancaDbContext db, Guid id, Action<Usuario> alterar, CancellationToken ct)
    {
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (usuario is null) return Respostas.NaoEncontrado("Usuário");
        alterar(usuario);
        await db.SaveChangesAsync(ct);
        return Results.Ok(UsuarioResposta.De(usuario));
    }
}
