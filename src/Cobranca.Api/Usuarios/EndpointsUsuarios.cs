using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Usuarios;

public record UsuarioDto(Guid Id, string Nome, string Email, PerfilUsuario Perfil, bool Ativo,
    TimeOnly InicioExpediente, TimeOnly FimExpediente, double? PartidaLatitude, double? PartidaLongitude, string? PartidaEndereco,
    string? ChavePix);

public record NovoUsuario(string? Nome, string? Email, string? Senha, PerfilUsuario Perfil,
    TimeOnly? InicioExpediente, TimeOnly? FimExpediente, double? PartidaLatitude, double? PartidaLongitude, string? PartidaEndereco,
    string? ChavePix);

public record AlteracaoUsuario(string? Nome, TimeOnly InicioExpediente, TimeOnly FimExpediente,
    double? PartidaLatitude, double? PartidaLongitude, string? PartidaEndereco, string? ChavePix);

public record NovaSenha(string? Senha);
public record TrocaDeSenha(string? SenhaAtual, string? NovaSenha);

/// <summary>Seção 2: o dono cadastra e administra a equipe (RN-06, RN-07, RN-35).</summary>
public static class EndpointsUsuarios
{
    public static void MapUsuarios(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/usuarios").WithTags("Usuários");
        g.MapGet("", Listar).RequireAuthorization(Politicas.Dono);
        g.MapGet("/eu", Eu);
        g.MapPost("", Criar).RequireAuthorization(Politicas.Dono);
        g.MapPut("/{id:guid}", Alterar);
        g.MapPost("/{id:guid}/desativar", Desativar).RequireAuthorization(Politicas.Dono);
        g.MapPost("/{id:guid}/reativar", Reativar).RequireAuthorization(Politicas.Dono);
        g.MapPost("/{id:guid}/senha", RedefinirSenha).RequireAuthorization(Politicas.Dono);

        app.MapPost("/conta/senha", TrocarMinhaSenha).WithTags("Usuários");
    }

    private static async Task<IResult> Listar(CobrancaDbContext db) =>
        Results.Ok((await db.Usuarios.AsNoTracking().OrderBy(u => u.Nome).ToListAsync()).Select(Dto));

    /// <summary>O próprio usuário (o vendedor usa para a rota: partida e expediente).</summary>
    private static async Task<IResult> Eu(Sessao eu, CobrancaDbContext db) =>
        Results.Ok(Dto(await db.Usuarios.AsNoTracking().FirstAsync(u => u.Id == eu.UsuarioId)));

    private static async Task<IResult> Criar(NovoUsuario n, Sessao eu, CobrancaDbContext db, ConfiguracaoLogin login)
    {
        if (string.IsNullOrWhiteSpace(n.Nome)) return Erro.Regra("Informe o nome.");
        if (ValidarSenha(n.Senha) is { } erroSenha) return Erro.Regra(erroSenha);
        var email = (n.Email ?? "").Trim().ToLowerInvariant();
        if (await ValidarEmail(email, db, login) is { } erroEmail) return erroEmail;

        var usuario = new Usuario(eu.LojaId, n.Nome, email, Senhas.GerarHash(n.Senha!), n.Perfil);
        if (n.InicioExpediente is { } ini && n.FimExpediente is { } fim) usuario.DefinirExpediente(ini, fim);
        if (DefinirPartida(usuario, n.PartidaLatitude, n.PartidaLongitude, n.PartidaEndereco) is { } erroPartida) return erroPartida;
        usuario.DefinirChavePix(n.ChavePix);
        db.Usuarios.Add(usuario);
        if (usuario.Perfil == PerfilUsuario.Vendedor) await Locais.DoVendedor(db, usuario); // o "carro" do vendedor
        await db.SaveChangesAsync();
        return Results.Created($"/usuarios/{usuario.Id}", Dto(usuario));
    }

    /// <summary>O dono altera qualquer um; o vendedor só os próprios dados de rota (expediente, partida, PIX).</summary>
    private static async Task<IResult> Alterar(Guid id, AlteracaoUsuario a, Sessao eu, CobrancaDbContext db)
    {
        if (!eu.EhDono && id != eu.UsuarioId) return Erro.Proibido("Você só pode alterar os seus próprios dados.");
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id);
        if (usuario is null) return Erro.NaoEncontrado("Usuário");

        if (eu.EhDono && !string.IsNullOrWhiteSpace(a.Nome)) usuario.AlterarNome(a.Nome);
        usuario.DefinirExpediente(a.InicioExpediente, a.FimExpediente);
        if (DefinirPartida(usuario, a.PartidaLatitude, a.PartidaLongitude, a.PartidaEndereco) is { } erro) return erro;
        usuario.DefinirChavePix(a.ChavePix);
        await db.SaveChangesAsync();
        return Results.Ok(Dto(usuario));
    }

    /// <summary>RN-07: desativado não entra (e perde a sessão na hora), mas o histórico fica.</summary>
    private static async Task<IResult> Desativar(Guid id, Sessao eu, CobrancaDbContext db)
    {
        if (id == eu.UsuarioId) return Erro.Regra("Você não pode desativar a si mesmo.");
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id);
        if (usuario is null) return Erro.NaoEncontrado("Usuário");
        usuario.Desativar();
        await db.SaveChangesAsync();
        return Results.Ok(Dto(usuario));
    }

    private static async Task<IResult> Reativar(Guid id, CobrancaDbContext db)
    {
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id);
        if (usuario is null) return Erro.NaoEncontrado("Usuário");
        usuario.Reativar();
        await db.SaveChangesAsync();
        return Results.Ok(Dto(usuario));
    }

    /// <summary>O dono define uma senha nova para alguém da equipe (ex.: esqueceu). As sessões dessa pessoa caem.</summary>
    private static async Task<IResult> RedefinirSenha(Guid id, NovaSenha n, CobrancaDbContext db)
    {
        if (ValidarSenha(n.Senha) is { } erro) return Erro.Regra(erro);
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id);
        if (usuario is null) return Erro.NaoEncontrado("Usuário");
        usuario.AlterarSenha(Senhas.GerarHash(n.Senha!));
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    /// <summary>A pessoa troca a própria senha. As outras sessões caem; esta recebe um token novo.</summary>
    private static async Task<IResult> TrocarMinhaSenha(TrocaDeSenha t, Sessao eu, CobrancaDbContext db, ConfiguracaoLogin login, TimeProvider relogio)
    {
        var usuario = await db.Usuarios.FirstAsync(u => u.Id == eu.UsuarioId);
        if (!Senhas.Confere(usuario.SenhaHash, t.SenhaAtual ?? "")) return Erro.Regra("A senha atual não confere.");
        if (ValidarSenha(t.NovaSenha) is { } erro) return Erro.Regra(erro);
        usuario.AlterarSenha(Senhas.GerarHash(t.NovaSenha!));
        await db.SaveChangesAsync();
        return Results.Ok(LoginEndpoints.Emitir(login, relogio,
            new UsuarioLogado(usuario.Id.ToString(), usuario.Nome, usuario.Email, usuario.Perfil.ToString(), usuario.LojaId),
            Senhas.Versao(usuario.SenhaHash)));
    }

    internal static string? ValidarSenha(string? senha) =>
        senha is null || senha.Length < Senhas.TamanhoMinimo ? $"A senha precisa de pelo menos {Senhas.TamanhoMinimo} caracteres."
        : senha.Length > 128 ? "A senha pode ter no máximo 128 caracteres."
        : null;

    /// <summary>O e-mail é o login: único no sistema todo e diferente do e-mail do administrador.</summary>
    internal static async Task<IResult?> ValidarEmail(string email, CobrancaDbContext db, ConfiguracaoLogin login)
    {
        if (email.Length is < 3 or > 254 || !email.Contains('@') || email.Contains(' '))
            return Erro.Regra("E-mail inválido.");
        if (email == login.AdminEmail || await db.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email))
            return Erro.Conflito("Este e-mail já está em uso.");
        return null;
    }

    private static IResult? DefinirPartida(Usuario u, double? latitude, double? longitude, string? endereco)
    {
        if (latitude.HasValue != longitude.HasValue) return Erro.Regra("Informe latitude e longitude juntas.");
        if (latitude is { } lat && longitude is { } lon)
        {
            if (lat is < -90 or > 90 || lon is < -180 or > 180) return Erro.Regra("Coordenadas inválidas.");
            u.DefinirPartida(lat, lon, string.IsNullOrWhiteSpace(endereco) ? null : endereco.Trim());
        }
        return null;
    }

    internal static UsuarioDto Dto(Usuario u) => new(u.Id, u.Nome, u.Email, u.Perfil, u.Ativo, u.InicioExpediente, u.FimExpediente,
        u.PartidaLatitude, u.PartidaLongitude, u.PartidaEndereco, u.ChavePix);
}
