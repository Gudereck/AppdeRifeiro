using System.Threading.RateLimiting;
using Cobranca.Api.Autenticacao;
using Cobranca.Api.Dados;
using Cobranca.Infrastructure.Dados;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

// Lê o .env da raiz do projeto (procura nas pastas acima). NoClobber: uma variável
// de ambiente real (ex.: no servidor) vale mais que o arquivo. Sem .env, não faz nada.
DotNetEnv.Env.TraversePath().NoClobber().Load();

var builder = WebApplication.CreateBuilder(args);

var conexao = builder.Configuration.GetConnectionString("Cobranca")
    ?? throw new InvalidOperationException(
        "Falta a variável ConnectionStrings__Cobranca. Copie .env.example para .env e preencha.");

var jwt = builder.Configuration.GetSection("Jwt").Get<OpcoesJwt>() ?? new OpcoesJwt();
jwt.ChaveDeAssinatura(); // falha já ao subir se a chave não estiver configurada

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<GeradorDeToken>();
builder.Services.AddScoped<ILojaAtual, LojaDoToken>();
builder.Services.AddDbContext<CobrancaDbContext>(o => o.UseNpgsql(conexao));

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // mantém os nomes curtos do token ("sub", "perfil", "loja_id")
        o.TokenValidationParameters = jwt.ParametrosDeValidacao();
    });
builder.Services.AddAuthorization();

// Freio contra quem tenta adivinhar senhas: por IP, no login.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(LimiteLogin.Politica, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = LimiteLogin.TentativasPorMinuto, Window = TimeSpan.FromMinutes(1) }));
});

// A API só é alcançada pelo Caddy (rede interna do Docker), então confiamos no IP que ele repassa.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

var app = builder.Build();

using (var escopo = app.Services.CreateScope())
{
    var db = escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>();
    var log = escopo.ServiceProvider.GetRequiredService<ILogger<Program>>();

    // Em produção (docker-compose.prod.yml) as migrations são aplicadas ao subir a API.
    if (app.Configuration.GetValue<bool>("APLICAR_MIGRATIONS"))
        db.Database.Migrate();

    await Semeador.CriarAdministrador(db, app.Configuration, log);
    if (app.Configuration.GetValue<bool>("SEMEAR_DEMO"))
        await Semeador.CriarDemonstracao(db, TimeProvider.System, log);
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/saude", () => Results.Ok(new { status = "ok" }));
app.MapAutenticacao();

app.Run();
