using System.Threading.RateLimiting;
using Cobranca.Api.Admin;
using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Api.Dados;
using Cobranca.Api.Seguranca;
using Cobranca.Infrastructure.Dados;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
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

builder.WebHost.ConfigureKestrel(o =>
{
    o.AddServerHeader = false;                    // não anuncia qual servidor é
    o.Limits.MaxRequestBodySize = 1 * 1024 * 1024; // 1 MB: o maior pedido hoje é um JSON pequeno
});

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<TratamentoDeErros>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton<GeradorDeToken>();
builder.Services.AddSingleton<BloqueioDeLogin>();
builder.Services.AddScoped<ILojaAtual, LojaDoToken>();
builder.Services.AddDbContext<CobrancaDbContext>(o => o.UseNpgsql(conexao)); // EF Core: consultas sempre parametrizadas

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // mantém os nomes curtos do token ("sub", "perfil", "loja_id")
        o.TokenValidationParameters = jwt.ParametrosDeValidacao();
        o.Events = new JwtBearerEvents
        {
            // Token com assinatura válida: confere no banco se a pessoa ainda pode entrar.
            OnTokenValidated = async ctx =>
            {
                var http = ctx.HttpContext;
                var db = http.RequestServices.GetRequiredService<CobrancaDbContext>();
                var hoje = http.RequestServices.GetRequiredService<TimeProvider>().Hoje();
                var usuario = await VerificacaoDeSessao.Conferir(ctx.Principal!, db, hoje);
                if (usuario is null)
                {
                    Log(http).SessaoRevogada(ctx.Principal!.FindFirst(Claims.Id)?.Value, http.Request.Path, http.Ip());
                    ctx.Fail("A sessão não vale mais.");
                    return;
                }
                VerificacaoDeSessao.Guardar(http, usuario);
            },
            OnAuthenticationFailed = ctx =>
            {
                if (ctx.Exception.Message != "A sessão não vale mais.")
                    Log(ctx.HttpContext).TokenInvalido(ctx.Exception.GetType().Name, ctx.HttpContext.Request.Path, ctx.HttpContext.Ip());
                return Task.CompletedTask;
            },
            OnForbidden = ctx =>
            {
                var u = ctx.HttpContext.User;
                Log(ctx.HttpContext).AcessoNegado(u.FindFirst(Claims.Id)?.Value, u.FindFirst(Claims.Perfil)?.Value,
                    ctx.HttpContext.Request.Path, ctx.HttpContext.Ip());
                return Task.CompletedTask;
            },
        };
    });

builder.Services.AddAuthorizationBuilder()
    // Padrão: toda rota exige login. Uma rota aberta precisa dizer AllowAnonymous.
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy(Politicas.Admin, p => p.RequireRole("Admin"))
    .AddPolicy(Politicas.Dono, p => p.RequireRole("Dono").RequireClaim(Claims.LojaId))
    .AddPolicy(Politicas.Loja, p => p.RequireRole("Dono", "Vendedor").RequireClaim(Claims.LojaId));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = (ctx, _) =>
    {
        Log(ctx.HttpContext).LimiteExcedido(ctx.HttpContext.Request.Path, ctx.HttpContext.Ip());
        return ValueTask.CompletedTask;
    };
    // Toda a API: 300 requisições por minuto por IP (uso normal fica bem abaixo disso).
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Ip() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) }));
    // Login: 10 tentativas por minuto por IP (além do bloqueio por e-mail).
    o.AddPolicy(LimiteLogin.Politica, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Ip() ?? "desconhecido",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = LimiteLogin.TentativasPorMinuto, Window = TimeSpan.FromMinutes(1) }));
});

// A API só é alcançada pelo Caddy (rede interna do Docker), então confiamos no IP que ele repassa.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// Sem CORS de propósito: o site e a API estão no mesmo endereço (o Caddy junta os dois),
// então o navegador bloqueia chamadas vindas de qualquer outro site.

var app = builder.Build();

using (var escopo = app.Services.CreateScope())
{
    var log = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(LogSeguranca.Categoria);
    ConferenciaDeAmbiente.Conferir(app.Configuration, app.Environment, log); // em produção, para aqui se algo estiver inseguro

    var db = escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>();
    // Em produção (docker-compose.prod.yml) as migrations são aplicadas ao subir a API.
    if (app.Configuration.GetValue<bool>("APLICAR_MIGRATIONS"))
        db.Database.Migrate();

    await Semeador.CriarAdministrador(db, app.Configuration, log);
    if (app.Configuration.GetValue<bool>("SEMEAR_DEMO"))
        await Semeador.CriarDemonstracao(db, TimeProvider.System, log);
}

app.UseForwardedHeaders();
app.UseExceptionHandler(); // em produção: resposta genérica, sem pilha de chamadas
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous(); // documentação da API só em desenvolvimento
}

app.MapGet("/saude", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapAutenticacao();
app.MapAdmin();

app.Run();

static ILogger Log(HttpContext http) =>
    http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(LogSeguranca.Categoria);
