using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ILojaAtual, LojaDoHeader>();
builder.Services.AddDbContext<CobrancaDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("Cobranca")));

var app = builder.Build();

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
