using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

// Lê o .env da raiz do projeto (procura nas pastas acima). NoClobber: uma variável
// de ambiente real (ex.: no servidor) vale mais que o arquivo. Sem .env, não faz nada.
DotNetEnv.Env.TraversePath().NoClobber().Load();

var builder = WebApplication.CreateBuilder(args);

var conexao = builder.Configuration.GetConnectionString("Cobranca")
    ?? throw new InvalidOperationException(
        "Falta a variável ConnectionStrings__Cobranca. Copie .env.example para .env e preencha.");

builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ILojaAtual, LojaDoHeader>();
builder.Services.AddDbContext<CobrancaDbContext>(o => o.UseNpgsql(conexao));

var app = builder.Build();

// Em produção (docker-compose.prod.yml) as migrations são aplicadas ao subir a API.
if (app.Configuration.GetValue<bool>("APLICAR_MIGRATIONS"))
{
    using var escopo = app.Services.CreateScope();
    escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>().Database.Migrate();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/saude", () => Results.Ok(new { status = "ok" }));

app.Run();

/// <summary>
/// Provisório: lê a loja do header "X-Loja-Id" até o login (RN-06) existir.
/// Depois, a loja vem do token do usuário logado.
/// </summary>
internal class LojaDoHeader(IHttpContextAccessor http) : ILojaAtual
{
    public Guid LojaId =>
        Guid.TryParse(http.HttpContext?.Request.Headers["X-Loja-Id"], out var id) ? id : Guid.Empty;
}
