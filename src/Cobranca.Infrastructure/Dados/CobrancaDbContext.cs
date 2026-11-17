using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Infrastructure.Dados;

public class CobrancaDbContext(DbContextOptions<CobrancaDbContext> options, ILojaAtual lojaAtual) : DbContext(options)
{
    // Lido a cada consulta pelo filtro global (RN-02).
    public Guid LojaIdAtual => lojaAtual.LojaId;

    public DbSet<Loja> Lojas => Set<Loja>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Venda> Vendas => Set<Venda>();
    public DbSet<ItemVenda> ItensVenda => Set<ItemVenda>();
    public DbSet<Parcela> Parcelas => Set<Parcela>();
    public DbSet<Pagamento> Pagamentos => Set<Pagamento>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // RN-21: todo dinheiro é numeric(10,2).
        builder.Properties<decimal>().HavePrecision(10, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.ApplyConfigurationsFromAssembly(typeof(CobrancaDbContext).Assembly);

        // RN-02: toda entidade da loja filtra pela loja do usuário logado.
        foreach (var tipo in b.Model.GetEntityTypes().Where(t => typeof(EntidadeDaLoja).IsAssignableFrom(t.ClrType)))
        {
            typeof(CobrancaDbContext)
                .GetMethod(nameof(AplicarFiltroDaLoja), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                .MakeGenericMethod(tipo.ClrType)
                .Invoke(this, [b]);
        }
    }

    private void AplicarFiltroDaLoja<T>(ModelBuilder b) where T : EntidadeDaLoja
    {
        b.Entity<T>().HasQueryFilter(e => e.LojaId == LojaIdAtual);
        b.Entity<T>().HasIndex(e => e.LojaId);
        b.Entity<T>().HasOne<Loja>().WithMany().HasForeignKey(e => e.LojaId).OnDelete(DeleteBehavior.Restrict);
    }
}
