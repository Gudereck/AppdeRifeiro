using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Endpoints;

public record LoginPedido(string Email, string Senha);
public record EsqueciSenhaPedido(string Email);
public record RedefinirSenhaPedido(string Codigo, string NovaSenha);
public record TrocarSenhaPedido(string SenhaAtual, string NovaSenha);

/// <summary>Perfil: "Dono", "Vendedor" ou "Admin". O administrador não tem loja (LojaId vazio).</summary>
public record UsuarioResposta(Guid Id, Guid LojaId, string Nome, string Email, string Perfil, bool Ativo,
    TimeOnly InicioExpediente, TimeOnly FimExpediente, double? PartidaLatitude, double? PartidaLongitude, string? PartidaEndereco)
{
    public static UsuarioResposta De(Usuario u) => new(u.Id, u.LojaId, u.Nome, u.Email, u.Perfil.ToString(), u.Ativo,
        u.InicioExpediente, u.FimExpediente, u.PartidaLatitude, u.PartidaLongitude, u.PartidaEndereco);

    public static UsuarioResposta De(Administrador a) => new(a.Id, Guid.Empty, a.Nome, a.Email, Politicas.PerfilAdmin, a.Ativo,
        new TimeOnly(8, 0), new TimeOnly(18, 0), null, null, null);
}

public record LojaResposta(Guid Id, string NomeFantasia, string Cidade, string UF, SituacaoAssinatura Situacao, bool PermiteVendas,
    bool MultaEJurosAtivos, decimal PercentualMulta, decimal PercentualJurosMensal, int MinutosPorVisita)
{
    public static LojaResposta De(Loja l, SituacaoAssinatura s) => new(l.Id, l.NomeFantasia, l.Cidade, l.UF, s,
        Assinatura.PermiteVendas(s), l.MultaEJurosAtivos, l.PercentualMulta, l.PercentualJurosMensal, l.MinutosPorVisita);
}

/// <summary>Loja vem nula para o administrador.</summary>
public record LoginResposta(string Token, DateTime ExpiraEm, UsuarioResposta Usuario, LojaResposta? Loja);

public record SessaoResposta(UsuarioResposta Usuario, LojaResposta? Loja);

public static class AutenticacaoEndpoints
{
    private const string LoginInvalido = "E-mail ou senha incorretos.";

    public static void Mapear(IEndpointRouteBuilder app)
    {
        // RN-05, RN-06, RN-07. A mesma mensagem para e-mail e senha errados, para não revelar quais e-mails existem.
        app.MapPost("/auth/login", async (LoginPedido pedido, CobrancaDbContext db, EmissorDeToken tokens, Relogio relogio, CancellationToken ct) =>
        {
            var email = Normalizar(pedido.Email);
            var senha = pedido.Senha ?? "";

            var usuario = await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email, ct);
            if (usuario is null)
            {
                // Não é de nenhuma loja: pode ser o administrador do sistema.
                var admin = await db.Administradores.FirstOrDefaultAsync(a => a.Email == email, ct);
                if (admin is null) Senhas.Confere(Senhas.HashFalso, senha);
                if (admin is null || !admin.Ativo || !Senhas.Confere(admin.SenhaHash, senha))
                    return Results.Problem(title: LoginInvalido, statusCode: StatusCodes.Status401Unauthorized);
                var (tokenAdmin, expiraAdmin) = tokens.Emitir(admin);
                return Results.Ok(new LoginResposta(tokenAdmin, expiraAdmin, UsuarioResposta.De(admin), null));
            }

            if (!Senhas.Confere(usuario.SenhaHash, senha))
                return Results.Problem(title: LoginInvalido, statusCode: StatusCodes.Status401Unauthorized);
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
        .RequireRateLimiting(Limites.Login)
        .WithTags("Autenticação");

        // Quem sou eu e como está a loja (o app chama ao abrir, para saber se pode vender: RN-04).
        app.MapGet("/eu", async (UsuarioLogado eu, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            if (eu.EhAdmin)
            {
                var admin = await db.Administradores.FirstOrDefaultAsync(a => a.Id == eu.Id, ct);
                return admin is { Ativo: true } ? Results.Ok(new SessaoResposta(UsuarioResposta.De(admin), null)) : Results.Unauthorized();
            }
            var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == eu.Id, ct);
            if (usuario is null || !usuario.Ativo) return Results.Unauthorized();
            var loja = await db.Lojas.FirstAsync(l => l.Id == usuario.LojaId, ct);
            var situacao = await Consultas.SituacaoDaLojaAsync(db, loja.Id, relogio.Hoje, ct);
            return Results.Ok(new SessaoResposta(UsuarioResposta.De(usuario), LojaResposta.De(loja, situacao)));
        })
        .RequireAuthorization(Politicas.Logado)
        .WithTags("Autenticação");

        // Trocar a própria senha: pede a atual, para um celular esquecido aberto não bastar.
        app.MapPost("/eu/senha", async (TrocarSenhaPedido pedido, UsuarioLogado eu, CobrancaDbContext db, CancellationToken ct) =>
        {
            if (ValidarNova(pedido.NovaSenha) is { } invalida) return invalida;

            if (eu.EhAdmin)
            {
                var admin = await db.Administradores.FirstAsync(a => a.Id == eu.Id, ct);
                if (!Senhas.Confere(admin.SenhaHash, pedido.SenhaAtual ?? "")) return SenhaAtualErrada();
                admin.AlterarSenha(Senhas.GerarHash(pedido.NovaSenha));
            }
            else
            {
                var usuario = await db.Usuarios.FirstAsync(u => u.Id == eu.Id, ct);
                if (!Senhas.Confere(usuario.SenhaHash, pedido.SenhaAtual ?? "")) return SenhaAtualErrada();
                usuario.AlterarSenha(Senhas.GerarHash(pedido.NovaSenha));
            }
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        })
        .RequireAuthorization(Politicas.Logado)
        .RequireRateLimiting(Limites.Login)
        .WithTags("Autenticação");

        // "Esqueci a senha": manda um link por e-mail. Responde igual exista ou não o e-mail,
        // para ninguém descobrir quem tem conta.
        app.MapPost("/auth/esqueci-senha", async (EsqueciSenhaPedido pedido, CobrancaDbContext db, IEnviadorEmail enviador,
            OpcoesSite site, IWebHostEnvironment ambiente, Relogio relogio, ILoggerFactory logs, CancellationToken ct) =>
        {
            var email = Normalizar(pedido.Email);
            var usuario = await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email && u.Ativo, ct);
            var baseDoLink = site.Base(ambiente);
            if (usuario is not null && baseDoLink is null)
                logs.CreateLogger("Conta").LogWarning("Site__Endereco não configurado: o e-mail de senha nova não foi enviado.");
            else if (usuario is not null)
            {
                var agora = relogio.Agora;
                foreach (var antigo in await db.RedefinicoesSenha.Where(r => r.UsuarioId == usuario.Id && r.UsadaEm == null).ToListAsync(ct))
                    antigo.Invalidar(agora);
                var (redefinicao, codigo) = RedefinicaoSenha.Criar(usuario.Id, agora);
                db.RedefinicoesSenha.Add(redefinicao);
                await db.SaveChangesAsync(ct);

                var link = $"{baseDoLink}/?redefinir={codigo}";
                var enviado = await enviador.EnviarAsync(usuario.Email, usuario.Nome, "Criar uma senha nova no RotaCred",
                    $"""
                    Olá, {usuario.Nome.Split(' ')[0]}.

                    Recebemos um pedido para criar uma senha nova para a sua conta no RotaCred.
                    Para criar, abra o link abaixo (ele vale por 1 hora e só pode ser usado uma vez):

                    {link}

                    Se não foi você que pediu, pode ignorar este e-mail: sua senha continua a mesma.
                    """, ct);
                if (!enviado) logs.CreateLogger("Conta").LogWarning("Pedido de senha nova para o usuário {Id} sem e-mail enviado.", usuario.Id);
            }
            return Results.Ok(new { mensagem = "Se o e-mail estiver cadastrado, enviamos um link para criar uma senha nova. Confira também a caixa de spam." });
        })
        .AllowAnonymous()
        .RequireRateLimiting(Limites.Conta)
        .WithTags("Autenticação");

        app.MapPost("/auth/redefinir-senha", async (RedefinirSenhaPedido pedido, CobrancaDbContext db, Relogio relogio, CancellationToken ct) =>
        {
            if (ValidarNova(pedido.NovaSenha) is { } invalida) return invalida;
            var hash = RedefinicaoSenha.Hash(pedido.Codigo ?? "");
            var redefinicao = await db.RedefinicoesSenha.FirstOrDefaultAsync(r => r.CodigoHash == hash, ct);
            var agora = relogio.Agora;
            if (redefinicao is null || !redefinicao.Valida(agora))
                return Respostas.Regra("RN-06", "Este link já foi usado ou expirou. Peça um novo em \"Esqueci a senha\".");

            var usuario = await db.Usuarios.IgnoreQueryFilters().FirstAsync(u => u.Id == redefinicao.UsuarioId, ct);
            if (!usuario.Ativo) return Respostas.Regra("RN-07", "Usuário desativado. Fale com o dono da loja.");
            usuario.AlterarSenha(Senhas.GerarHash(pedido.NovaSenha));
            redefinicao.Usar(agora);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { email = usuario.Email });
        })
        .AllowAnonymous()
        .RequireRateLimiting(Limites.Conta)
        .WithTags("Autenticação");
    }

    private static string Normalizar(string? email) => (email ?? "").Trim().ToLowerInvariant();

    internal static IResult? ValidarNova(string? senha) =>
        (senha ?? "").Length < Senhas.TamanhoMinimo
            ? Respostas.Regra("RN-06", $"A senha nova precisa ter pelo menos {Senhas.TamanhoMinimo} caracteres.")
            : null;

    private static IResult SenhaAtualErrada() => Respostas.Regra("RN-06", "A senha atual não confere.");
}
