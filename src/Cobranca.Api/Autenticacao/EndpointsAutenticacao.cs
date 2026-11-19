using Cobranca.Api.Comum;
using Cobranca.Api.Seguranca;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Autenticacao;

public static class EndpointsAutenticacao
{
    public record PedidoLogin(string? Email, string? Senha);

    private const string MsgFalha = "E-mail ou senha incorretos.";
    private const int TamanhoMaximoEmail = 254;
    private const int TamanhoMaximoSenha = 128; // evita gastar CPU calculando hash de textos enormes

    // Hash de uma senha qualquer: quando o e-mail não existe, conferimos contra ele
    // para a resposta demorar o mesmo e não revelar quais e-mails estão cadastrados.
    private static readonly string HashFalso = Senhas.Hash(Guid.NewGuid().ToString());

    public static void MapAutenticacao(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/auth").WithTags("Autenticação");
        g.MapPost("/login", Entrar).AllowAnonymous().RequireRateLimiting(LimiteLogin.Politica);
        g.MapGet("/eu", Eu); // exige login pela política padrão
    }

    /// <summary>RN-05, RN-06 e RN-07. O login é só e-mail e senha: a loja vem do cadastro do usuário.</summary>
    private static async Task<IResult> Entrar(
        PedidoLogin pedido, HttpContext http, CobrancaDbContext db, GeradorDeToken tokens,
        BloqueioDeLogin bloqueio, TimeProvider relogio, ILoggerFactory logs)
    {
        var log = logs.CreateLogger(LogSeguranca.Categoria);
        var ip = http.Ip();
        var email = (pedido.Email ?? "").Trim().ToLowerInvariant();
        var senha = pedido.Senha ?? "";

        // Validação no servidor: nada de confiar no formulário do navegador.
        if (email.Length is 0 or > TamanhoMaximoEmail || !email.Contains('@') || senha.Length is 0 or > TamanhoMaximoSenha)
            return Falha(401, MsgFalha);

        if (bloqueio.EstaBloqueado(email))
        {
            log.LoginBloqueado(email, ip);
            return Falha(429, $"Muitas senhas erradas para este e-mail. Tente de novo em {BloqueioDeLogin.Janela.TotalMinutes:0} minutos.");
        }

        IResult SenhaErrada()
        {
            var falhas = bloqueio.RegistrarFalha(email);
            log.LoginFalhou(email, ip, falhas);
            return Falha(401, MsgFalha);
        }

        var admin = await db.Administradores.FirstOrDefaultAsync(a => a.Email == email);
        if (admin is not null)
        {
            if (!Senhas.Confere(admin.SenhaHash, senha)) return SenhaErrada();
            if (!admin.Ativo)
            {
                log.LoginRecusado("admin_desativado", email, ip);
                return Falha(403, "Seu acesso foi desativado.");
            }
            bloqueio.Limpar(email);
            log.LoginOk("Admin", email, ip);
            return Results.Ok(tokens.Gerar(new UsuarioLogado(admin.Id, admin.Nome, admin.Email, "Admin", null, null)));
        }

        // O e-mail é único no sistema todo; a busca ignora o filtro por loja porque ainda não sabemos a loja.
        var usuario = await db.Usuarios.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Email == email);
        if (usuario is null)
        {
            Senhas.Confere(HashFalso, senha);
            return SenhaErrada();
        }
        if (!Senhas.Confere(usuario.SenhaHash, senha)) return SenhaErrada();

        // As mensagens abaixo só aparecem para quem acertou a senha.
        if (!usuario.Ativo)
        {
            log.LoginRecusado("usuario_desativado", email, ip);
            return Falha(403, "Seu acesso foi desativado. Fale com o dono da loja."); // RN-07
        }

        var loja = await db.Lojas.FirstAsync(l => l.Id == usuario.LojaId);
        if (!SituacaoDaLoja.PermiteLogin(await SituacaoDaLoja.Calcular(db, loja.Id, relogio.Hoje())))
        {
            log.LoginRecusado("loja_cancelada", email, ip);
            return Falha(403, "O plano desta loja foi cancelado. Fale com o suporte do RotaCred."); // RN-05
        }

        bloqueio.Limpar(email);
        log.LoginOk(usuario.Perfil.ToString(), email, ip);
        return Results.Ok(tokens.Gerar(new UsuarioLogado(
            usuario.Id, usuario.Nome, usuario.Email, usuario.Perfil.ToString(), loja.Id, loja.NomeFantasia)));
    }

    /// <summary>
    /// Quem está logado. A conferência no banco (ativo, loja, perfil) já foi feita ao validar o token.
    /// Usado quando o site é reaberto.
    /// </summary>
    private static IResult Eu(HttpContext http) =>
        VerificacaoDeSessao.Atual(http) is { } u ? Results.Ok(u) : Results.Unauthorized();

    private static IResult Falha(int status, string mensagem) => Results.Problem(statusCode: status, title: mensagem);
}

public static class LimiteLogin
{
    public const string Politica = "login";
    public const int TentativasPorMinuto = 10;
}
