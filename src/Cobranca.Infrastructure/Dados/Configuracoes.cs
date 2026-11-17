using Cobranca.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cobranca.Infrastructure.Dados;

internal class LojaConfig : IEntityTypeConfiguration<Loja>
{
    public void Configure(EntityTypeBuilder<Loja> e)
    {
        e.Property(x => x.Nome).HasMaxLength(200).IsRequired();
        e.Property(x => x.StatusAssinatura).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.PercentualMulta).HasPrecision(5, 2);
        e.Property(x => x.PercentualJurosMensal).HasPrecision(5, 2);
    }
}

internal class UsuarioConfig : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> e)
    {
        e.Property(x => x.Nome).HasMaxLength(200).IsRequired();
        e.Property(x => x.Email).HasMaxLength(254).IsRequired();
        e.HasIndex(x => x.Email).IsUnique();
        e.Property(x => x.Perfil).HasConversion<string>().HasMaxLength(20);
    }
}

internal class ProdutoConfig : IEntityTypeConfiguration<Produto>
{
    public void Configure(EntityTypeBuilder<Produto> e)
    {
        e.Property(x => x.Nome).HasMaxLength(200).IsRequired();
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CadastradoPorId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal class ClienteConfig : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> e)
    {
        e.Property(x => x.Nome).HasMaxLength(200).IsRequired();
        e.Property(x => x.Telefone).HasMaxLength(30).IsRequired();
        e.Property(x => x.Endereco).HasMaxLength(500).IsRequired();
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.VendedorId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => x.VendedorId);
    }
}

internal class VendaConfig : IEntityTypeConfiguration<Venda>
{
    public void Configure(EntityTypeBuilder<Venda> e)
    {
        e.Property(x => x.Frequencia).HasConversion<string>().HasMaxLength(20);
        e.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
        e.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.VendedorId).OnDelete(DeleteBehavior.Restrict);
        e.HasMany(x => x.Itens).WithOne().HasForeignKey(x => x.VendaId);
        e.HasMany(x => x.Parcelas).WithOne(x => x.Venda).HasForeignKey(x => x.VendaId);
        e.Navigation(x => x.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.Navigation(x => x.Parcelas).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.Ignore(x => x.Total);
        e.Ignore(x => x.ValorParcelado);
    }
}

internal class ItemVendaConfig : IEntityTypeConfiguration<ItemVenda>
{
    public void Configure(EntityTypeBuilder<ItemVenda> e)
    {
        e.HasOne<Produto>().WithMany().HasForeignKey(x => x.ProdutoId).OnDelete(DeleteBehavior.Restrict);
        e.Ignore(x => x.Subtotal);
    }
}

internal class ParcelaConfig : IEntityTypeConfiguration<Parcela>
{
    public void Configure(EntityTypeBuilder<Parcela> e)
    {
        e.HasMany(x => x.Pagamentos).WithOne().HasForeignKey(x => x.ParcelaId);
        e.Navigation(x => x.Pagamentos).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.HasIndex(x => x.Vencimento);
        e.Ignore(x => x.Saldo);
        e.Ignore(x => x.Status);
    }
}

internal class PagamentoConfig : IEntityTypeConfiguration<Pagamento>
{
    public void Configure(EntityTypeBuilder<Pagamento> e)
    {
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.RecebidoPorId).OnDelete(DeleteBehavior.Restrict);
    }
}
