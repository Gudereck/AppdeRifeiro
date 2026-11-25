using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Cobranca.Infrastructure.Dados;

/// <summary>
/// Usada só pelo "dotnet ef migrations add": monta o contexto sem a API, para ler o modelo.
/// Não conecta em banco nenhum (a conexão abaixo nunca é aberta).
/// </summary>
internal class FabricaDeDesign : IDesignTimeDbContextFactory<CobrancaDbContext>
{
    public CobrancaDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<CobrancaDbContext>().UseNpgsql("Host=design-time").Options, new SemLoja());

    private class SemLoja : ILojaAtual
    {
        public Guid LojaId => Guid.Empty;
    }
}
