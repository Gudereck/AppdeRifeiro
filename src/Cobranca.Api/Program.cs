using System.Threading.RateLimiting;
using Cobranca.Api.Autenticacao;
using Cobranca.Api.Fotos;
using Cobranca.Api.Telas;
using Cobranca.Infrastructure.Dados;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

// Lê o .env da raiz do projeto (procura nas pastas acima). NoClobber: uma variável
// de ambiente real (ex.: no servidor) vale mais que o arquivo. Sem .env, não faz nada.
DotNetEnv.Env.TraversePath().NoClobber().Load();

// Comando de terminal para cadastrar o administrador do sistema no .env
if (args.Length > 0 && args[0] == "criar-admin") return CriarAdmin.Executar();

var builder = WebApplication.CreateBuilder(args);

var conexao = builder.Configuration.GetConnectionString("Cobranca")
    ?? throw new InvalidOperationException(
        "Falta a variável ConnectionStrings__Cobranca. Copie .env.example para .env e preencha.");
var login = new ConfiguracaoLogin(builder.Configuration);

builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(login);
builder.Services.AddScoped<ILojaAtual, LojaDoToken>();
builder.Services.AddDbContext<CobrancaDbContext>(o => o.UseNpgsql(conexao));

// Fotos ficam numa pasta (FOTOS_PASTA); o banco guarda só o endereço.
var pastaFotos = builder.Configuration["FOTOS_PASTA"] is { Length: > 0 } p
    ? p
    : Path.Combine(builder.Environment.ContentRootPath, "..", "..", "dados", "fotos");
builder.Services.AddSingleton<IArmazenamentoFotos>(new FotosEmDisco(pastaFotos));

// RN-06: login com token (JWT) assinado pela JWT_CHAVE
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
{
    o.MapInboundClaims = false;
    o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidIssuer = ConfiguracaoLogin.Emissor,
        ValidAudience = ConfiguracaoLogin.Emissor,
        IssuerSigningKey = login.Chave,
        NameClaimType = "name",
        RoleClaimType = LoginEndpoints.ClaimPerfil,
        ClockSkew = TimeSpan.FromMinutes(1),
    };
});
builder.Services.AddAuthorization();

// Freia quem tenta adivinhar senha: 10 tentativas por minuto por endereço.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(LoginEndpoints.PoliticaLimite, http => RateLimitPartition.GetFixedWindowLimiter(
        http.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

// Comando de terminal para encher um banco vazio com lojas de exemplo. Só em desenvolvimento:
// em produção (ASPNETCORE_ENVIRONMENT diferente de Development) ele se recusa a rodar.
if (args.Length > 0 && args[0] == "semente")
{
    if (!app.Environment.IsDevelopment())
    {
        Console.WriteLine("O comando 'semente' só roda em desenvolvimento. Nada foi feito.");
        return 1;
    }
    return await SementeDemo.Executar(app.Services);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.Logger.LogInformation("Fotos gravadas em {Pasta}", ((FotosEmDisco)app.Services.GetRequiredService<IArmazenamentoFotos>()).Raiz);
if (!login.AdminConfigurado)
    app.Logger.LogWarning("Administrador não configurado. Rode: dotnet run --project src/Cobranca.Api -- criar-admin");

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/saude", () => Results.Ok(new { status = "ok" }));
app.MapLogin();
app.MapFotos();
app.MapTelas();

app.Run();
return 0;

/// <summary>Loja do usuário logado, tirada do token. Sem login (ou admin), fica vazia e nada da loja aparece.</summary>
internal class LojaDoToken(IHttpContextAccessor http) : ILojaAtual
{
    public Guid LojaId =>
        Guid.TryParse(http.HttpContext?.User.FindFirst(LoginEndpoints.ClaimLoja)?.Value, out var id) ? id : Guid.Empty;
}
