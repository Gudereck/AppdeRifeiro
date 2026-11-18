using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Endpoints;

public record LoginPedido(string Email, string Senha);

public record UsuarioResposta(Guid Id, Guid LojaId, string Nome, string Email, PerfilUsuario Perfil, bool Ativo,
    TimeOnly InicioExpediente, TimeOnly FimExpediente, double? PartidaLatitude, double? PartidaLongitude, string? PartidaEndereco)
{
    public static UsuarioResposta De(Usuario u) => new(u.Id, u.LojaId, u.Nome, u.Email, u.Perfil, u.Ativo,
        u.InicioExpediente, u.FimExpediente, u.PartidaLatitude, u.PartidaLongitude, u.PartidaEndereco);
}

public record LojaResposta(Guid Id, string NomeFantasia, string Cidade, string UF, SituacaoAssinatura Situacao, bool PermiteVendas,
    bool MultaEJurosAtivos, decimal PercentualMulta, decimal PercentualJurosMensal, int MinutosPorVisita)
{
    public static LojaResposta De(Loja l, SituacaoAssinatura s) => new(l.Id, l.NomeFantasia, l.Cidade, l.UF, s,
        Assinatura.PermiteVendas(s), l.MultaEJurosAtivos, l.PercentualMulta, l.PercentualJurosMensal, l.MinutosPorVisita);
}

public record LoginResposta(string Token, DateTime ExpiraEm, UsuarioResposta Usuario, LojaResposta Loja);

public record SessaoResposta(UsuarioResposta Usuario, LojaResposta Loja);

public static class AutenticacaoEndpoints
{
    public static void Mapear(IEndpointRouteBuilder app)
    {
        // RN-05, RN-06, RN-07. A mesma mensagem para e-mail e senha errados, para não revelar quais e-mails existem.
        app.MapPost("/auth/login", async (LoginPedido pedido, CobrancaDbContext db, EmissorDeToken tokens, Relogio relogio, CancellationToken ct) =>
        {
            var email = (pedido.Email ?? "").Trim().ToLowerInvariant();
            var usuario = await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email, ct);
            if (usuario is null || !Senhas.Confere(usuario.SenhaHash, pedido.Senha ?? ""))
                return Results.Problem(title: "E-mail ou senha incorretos.", statusCode: StatusCodes.Status401Unauthorized);
            if (!usuario.Ativo)
                return Respostas.Regra("RN-07", "Usuário desativado. Fale com o dono da loja.");

            var loja = await db.Lojas.FirstAsync(l => l.Id == usuario.LojaId, ct);
            var situacao = await Consultas.SituacaoDaLojaAsync(db, loja.Id, relogio.Hoje, ct);
            if (!Assinatura.PermiteLogin(situacao))
                return Respostas.Regra("RN-05", "A assinatura desta loja foi cancelada.");

            var (token, expiraEm) = tokens.Emitir(usuario);
            return Results.Ok(new LoginResposta(token, expiraEm, UsuarioResposta.De(usuario), LojaResposta.De(loja, situacao)));
        })
        .AllowAnonymous()
        .WithTags("Autenticação");

        // Quem sou eu e como está a loja (o app chama ao abrir, para saber se pode vender: RN-04).
        app.MapGet("/eu", async (UsuarioLogado eu, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == eu.Id, ct);
            if (usuario is null || !usuario.Ativo) return Results.Unauthorized();
            var loja = await db.Lojas.FirstAsync(l => l.Id == usuario.LojaId, ct);
            var situacao = await Consultas.SituacaoDaLojaAsync(db, loja.Id, relogio.Hoje, ct);
            return Results.Ok(new SessaoResposta(UsuarioResposta.De(usuario), LojaResposta.De(loja, situacao)));
        })
        .RequireAuthorization()
        .WithTags("Autenticação");
    }
}
