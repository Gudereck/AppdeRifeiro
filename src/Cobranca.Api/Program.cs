using System.Threading.RateLimiting;
using Cobranca.Api.Autenticacao;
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

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

if (!login.AdminConfigurado)
    app.Logger.LogWarning("Administrador não configurado. Rode: dotnet run --project src/Cobranca.Api -- criar-admin");

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/saude", () => Results.Ok(new { status = "ok" }));
app.MapLogin();

app.Run();
return 0;

/// <summary>Loja do usuário logado, tirada do token. Sem login (ou admin), fica vazia e nada da loja aparece.</summary>
internal class LojaDoToken(IHttpContextAccessor http) : ILojaAtual
{
    public Guid LojaId =>
        Guid.TryParse(http.HttpContext?.User.FindFirst(LoginEndpoints.ClaimLoja)?.Value, out var id) ? id : Guid.Empty;
}
