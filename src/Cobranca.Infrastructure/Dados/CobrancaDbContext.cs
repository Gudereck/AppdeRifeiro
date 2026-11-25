using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Infrastructure.Dados;

public class CobrancaDbContext(DbContextOptions<CobrancaDbContext> options, ILojaAtual lojaAtual) : DbContext(options)
{
    // Lido a cada consulta pelo filtro global (RN-02).
    public Guid LojaIdAtual => lojaAtual.LojaId;

    // Plataforma (sem filtro por loja: só o administrador acessa pela API)
    public DbSet<Plano> Planos => Set<Plano>();
    public DbSet<Loja> Lojas => Set<Loja>();
    public DbSet<Assinatura> Assinaturas => Set<Assinatura>();
    public DbSet<Mensalidade> Mensalidades => Set<Mensalidade>();
    public DbSet<Administrador> Administradores => Set<Administrador>();
    public DbSet<RedefinicaoSenha> RedefinicoesSenha => Set<RedefinicaoSenha>();

    // Dados de cada loja (filtrados pela loja do usuário logado)
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<Variacao> Variacoes => Set<Variacao>();
    public DbSet<LocalEstoque> LocaisEstoque => Set<LocalEstoque>();
    public DbSet<Transferencia> Transferencias => Set<Transferencia>();
    public DbSet<MovimentoEstoque> MovimentosEstoque => Set<MovimentoEstoque>();
    public DbSet<Venda> Vendas => Set<Venda>();
    public DbSet<ItemVenda> ItensVenda => Set<ItemVenda>();
    public DbSet<Acerto> Acertos => Set<Acerto>();
    public DbSet<AcertoItem> AcertosItens => Set<AcertoItem>();
    public DbSet<Parcela> Parcelas => Set<Parcela>();
    public DbSet<Pagamento> Pagamentos => Set<Pagamento>();
    public DbSet<DescontoParcela> DescontosParcela => Set<DescontoParcela>();
    public DbSet<Ocorrencia> Ocorrencias => Set<Ocorrencia>();
    public DbSet<Credito> Creditos => Set<Credito>();
    public DbSet<Rota> Rotas => Set<Rota>();
    public DbSet<ParadaRota> ParadasRota => Set<ParadaRota>();
    public DbSet<Visita> Visitas => Set<Visita>();
    public DbSet<Lembrete> Lembretes => Set<Lembrete>();
    public DbSet<CategoriaDespesa> CategoriasDespesa => Set<CategoriaDespesa>();
    public DbSet<Despesa> Despesas => Set<Despesa>();
    public DbSet<Fechamento> Fechamentos => Set<Fechamento>();

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // RN-21: todo dinheiro é numeric(10,2).
        builder.Properties<decimal>().HavePrecision(10, 2);

        // Enums gravados como texto: legível no banco e não quebra se a ordem mudar.
        builder.Properties<PerfilUsuario>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<ModalidadeVenda>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<FormaPagamento>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<TipoLocalEstoque>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<TipoMovimentoEstoque>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<ResultadoVisita>().HaveConversion<string>().HaveMaxLength(20);
        builder.Properties<TipoOcorrencia>().HaveConversion<string>().HaveMaxLength(30);
        builder.Properties<AcertoOcorrencia>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Os Ids da plataforma também nascem no código (Guid v7). Sem isto, o EF trataria uma
        // mensalidade nova, criada pela assinatura, como registro existente e tentaria um UPDATE.
        b.Entity<Plano>().Property(x => x.Id).ValueGeneratedNever();
        b.Entity<Loja>().Property(x => x.Id).ValueGeneratedNever();
        b.Entity<Assinatura>().Property(x => x.Id).ValueGeneratedNever();
        b.Entity<Mensalidade>().Property(x => x.Id).ValueGeneratedNever();
        b.Entity<Administrador>().Property(x => x.Id).ValueGeneratedNever();

        foreach (var tipo in b.Model.GetEntityTypes().ToList())
            if (typeof(EntidadeDaLoja).IsAssignableFrom(tipo.ClrType))
                ConfigurarEntidadeDaLojaMetodo.MakeGenericMethod(tipo.ClrType).Invoke(this, [b]);

        b.ApplyConfigurationsFromAssembly(typeof(CobrancaDbContext).Assembly);
    }

    private static readonly System.Reflection.MethodInfo ConfigurarEntidadeDaLojaMetodo =
        typeof(CobrancaDbContext).GetMethod(nameof(ConfigurarEntidadeDaLoja),
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

    private void ConfigurarEntidadeDaLoja<T>(ModelBuilder b) where T : EntidadeDaLoja
    {
        var e = b.Entity<T>();
        e.Property(x => x.Id).ValueGeneratedNever(); // o Id pode vir do celular (RN-40)

        // RN-02: toda consulta filtra pela loja do usuário logado.
        e.HasQueryFilter(x => x.LojaId == LojaIdAtual);

        // Chave (LojaId, Id): as filhas apontam para ela, e o banco recusa ligar registros de lojas diferentes.
        e.HasAlternateKey(x => new { x.LojaId, x.Id });
        e.HasOne<Loja>().WithMany().HasForeignKey(x => x.LojaId).OnDelete(DeleteBehavior.Restrict);

        // Sincronização (RN-42/RN-44): datas e versão da linha (xmin do PostgreSQL).
        e.Property(x => x.CriadoEm).HasColumnType("timestamp with time zone");
        e.Property(x => x.AtualizadoEm).HasColumnType("timestamp with time zone");
        e.Property<uint>("Versao").IsRowVersion();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        CarimbarDatas();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        CarimbarDatas();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void CarimbarDatas()
    {
        var agora = DateTime.UtcNow;
        foreach (var entrada in ChangeTracker.Entries<EntidadeDaLoja>())
        {
            if (entrada.State == EntityState.Added)
            {
                entrada.Property(x => x.CriadoEm).CurrentValue = agora;
                entrada.Property(x => x.AtualizadoEm).CurrentValue = agora;
            }
            else if (entrada.State == EntityState.Modified)
            {
                entrada.Property(x => x.AtualizadoEm).CurrentValue = agora;
            }
        }
    }
}
