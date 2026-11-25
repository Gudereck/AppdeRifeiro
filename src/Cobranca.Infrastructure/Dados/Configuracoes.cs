using Cobranca.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cobranca.Infrastructure.Dados;

// Convenção: toda chave estrangeira entre tabelas da loja é composta (LojaId, XxxId) → (LojaId, Id).
// Assim o banco recusa, por exemplo, uma venda de um cliente de outra loja.
// Nada é apagado em cascata, a não ser partes que não existem sozinhas (itens, parcelas, paradas, mensalidades).

// ---------------------------------------------------------------- Plataforma

internal class PlanoConfig : IEntityTypeConfiguration<Plano>
{
    public void Configure(EntityTypeBuilder<Plano> e)
    {
        e.Property(x => x.Nome).HasMaxLength(100).IsRequired();
        e.ToTable(t => t.HasCheckConstraint("CK_Planos_Valor", "\"ValorMensal\" >= 0"));
    }
}

internal class LojaConfig : IEntityTypeConfiguration<Loja>
{
    public void Configure(EntityTypeBuilder<Loja> e)
    {
        e.Property(x => x.NomeFantasia).HasMaxLength(200).IsRequired();
        e.Property(x => x.Documento).HasMaxLength(14).IsRequired();
        // Lojas migradas do modelo antigo ainda não têm documento ('') e não podem colidir entre si.
        e.HasIndex(x => x.Documento).IsUnique().HasFilter("\"Documento\" <> ''");
        e.Property(x => x.Telefone).HasMaxLength(30);
        e.Property(x => x.Cidade).HasMaxLength(100).IsRequired();
        e.Property(x => x.UF).HasMaxLength(2).IsFixedLength().IsRequired();
        e.Property(x => x.CriadaEm).HasColumnType("timestamp with time zone");
        e.Property(x => x.PercentualMulta).HasPrecision(5, 2);
        e.Property(x => x.PercentualJurosMensal).HasPrecision(5, 2);
        e.Property(x => x.ChavePix).HasMaxLength(100);
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Lojas_Multa", "\"PercentualMulta\" BETWEEN 0 AND 2"); // RN-30
            t.HasCheckConstraint("CK_Lojas_Juros", "\"PercentualJurosMensal\" >= 0");
            t.HasCheckConstraint("CK_Lojas_MinutosPorVisita", "\"MinutosPorVisita\" > 0");
        });
    }
}

internal class AssinaturaConfig : IEntityTypeConfiguration<Assinatura>
{
    public void Configure(EntityTypeBuilder<Assinatura> e)
    {
        e.HasOne<Loja>().WithMany().HasForeignKey(x => x.LojaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Plano>().WithMany().HasForeignKey(x => x.PlanoId).OnDelete(DeleteBehavior.Restrict);
        e.HasMany(x => x.Mensalidades).WithOne().HasForeignKey(x => x.AssinaturaId).OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.Mensalidades).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.Property(x => x.CanceladaEm).HasColumnType("timestamp with time zone");
        // Uma assinatura aberta por loja
        e.HasIndex(x => x.LojaId).IsUnique().HasFilter("\"CanceladaEm\" IS NULL");
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Assinaturas_DiaVencimento", "\"DiaVencimento\" BETWEEN 1 AND 28");
            t.HasCheckConstraint("CK_Assinaturas_Teste", "\"FimTeste\" >= \"Inicio\"");
        });
    }
}

internal class MensalidadeConfig : IEntityTypeConfiguration<Mensalidade>
{
    public void Configure(EntityTypeBuilder<Mensalidade> e)
    {
        e.HasIndex(x => new { x.AssinaturaId, x.Competencia }).IsUnique();
        e.HasIndex(x => x.Vencimento).HasFilter("\"PagaEm\" IS NULL"); // achar atrasadas rápido
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Mensalidades_Valor", "\"Valor\" >= 0");
            t.HasCheckConstraint("CK_Mensalidades_Competencia", "EXTRACT(DAY FROM \"Competencia\") = 1");
        });
    }
}

internal class AdministradorConfig : IEntityTypeConfiguration<Administrador>
{
    public void Configure(EntityTypeBuilder<Administrador> e)
    {
        e.Property(x => x.Nome).HasMaxLength(200).IsRequired();
        e.Property(x => x.Email).HasMaxLength(254).IsRequired();
        e.HasIndex(x => x.Email).IsUnique();
        e.Property(x => x.SenhaHash).HasMaxLength(200).IsRequired();
    }
}

internal class RedefinicaoSenhaConfig : IEntityTypeConfiguration<RedefinicaoSenha>
{
    public void Configure(EntityTypeBuilder<RedefinicaoSenha> e)
    {
        e.Property(x => x.CodigoHash).HasMaxLength(64).IsFixedLength().IsRequired();
        e.HasIndex(x => x.CodigoHash).IsUnique();
        e.HasIndex(x => x.UsuarioId);
        e.Property(x => x.CriadaEm).HasColumnType("timestamp with time zone");
        e.Property(x => x.ExpiraEm).HasColumnType("timestamp with time zone");
        e.Property(x => x.UsadaEm).HasColumnType("timestamp with time zone");
        // Sem chave estrangeira para Usuarios: a tabela de usuários tem filtro por loja, e o pedido é lido antes do login.
        // Apagar um usuário não acontece (RN-07: só desativa).
    }
}

// ---------------------------------------------------------------- Pessoas

internal class UsuarioConfig : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> e)
    {
        e.Property(x => x.Nome).HasMaxLength(200).IsRequired();
        e.Property(x => x.Email).HasMaxLength(254).IsRequired();
        e.HasIndex(x => x.Email).IsUnique(); // único no sistema todo: o login não pede a loja
        e.Property(x => x.SenhaHash).HasMaxLength(200).IsRequired();
        e.Property(x => x.PartidaEndereco).HasMaxLength(300);
        e.Property(x => x.ChavePix).HasMaxLength(100);
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Usuarios_Expediente", "\"FimExpediente\" > \"InicioExpediente\"");
            t.HasCheckConstraint("CK_Usuarios_Partida", "(\"PartidaLatitude\" IS NULL) = (\"PartidaLongitude\" IS NULL)");
        });
    }
}

internal class ClienteConfig : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> e)
    {
        e.Property(x => x.Nome).HasMaxLength(200).IsRequired();
        e.Property(x => x.Telefone).HasMaxLength(30).IsRequired();
        e.Property(x => x.Cpf).HasMaxLength(11).IsFixedLength();
        e.HasIndex(x => new { x.LojaId, x.Cpf }).IsUnique().HasFilter("\"Cpf\" IS NOT NULL");
        e.ComplexProperty(x => x.Endereco, en =>
        {
            en.Property(a => a.Logradouro).HasColumnName("Logradouro").HasMaxLength(200).IsRequired();
            en.Property(a => a.Numero).HasColumnName("Numero").HasMaxLength(20).IsRequired();
            en.Property(a => a.Complemento).HasColumnName("Complemento").HasMaxLength(100);
            en.Property(a => a.Bairro).HasColumnName("Bairro").HasMaxLength(100).IsRequired();
            en.Property(a => a.Cidade).HasColumnName("Cidade").HasMaxLength(100).IsRequired();
            en.Property(a => a.UF).HasColumnName("UF").HasMaxLength(2).IsFixedLength().IsRequired();
            en.Property(a => a.Cep).HasColumnName("Cep").HasMaxLength(8);
            en.Property(a => a.Referencia).HasColumnName("Referencia").HasMaxLength(300);
        });
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.VendedorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.ToTable(t => t.HasCheckConstraint("CK_Clientes_Localizacao", "(\"Latitude\" IS NULL) = (\"Longitude\" IS NULL)"));
    }
}

// ---------------------------------------------------------------- Catálogo e estoque

internal class CategoriaConfig : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> e)
    {
        e.Property(x => x.Nome).HasMaxLength(100).IsRequired();
        e.HasIndex(x => new { x.LojaId, x.Nome }).IsUnique();
    }
}

internal class ProdutoConfig : IEntityTypeConfiguration<Produto>
{
    public void Configure(EntityTypeBuilder<Produto> e)
    {
        e.Property(x => x.Nome).HasMaxLength(200).IsRequired();
        e.Property(x => x.FotoUrl).HasMaxLength(500);
        e.HasOne<Categoria>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.CategoriaId }).HasPrincipalKey(c => new { c.LojaId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.CadastradoPorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasMany(x => x.Variacoes).WithOne(v => v.Produto)
            .HasForeignKey(v => new { v.LojaId, v.ProdutoId }).HasPrincipalKey(p => new { p.LojaId, p.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.Navigation(x => x.Variacoes).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.Ignore(x => x.Padrao);
        e.Ignore(x => x.VariacaoUnica);
        e.ToTable(t => t.HasCheckConstraint("CK_Produtos_Preco", "\"Preco\" > 0")); // RN-09
    }
}

/// <summary>Cor/tamanho de um produto: é o que tem estoque e entra na venda.</summary>
internal class VariacaoConfig : IEntityTypeConfiguration<Variacao>
{
    public void Configure(EntityTypeBuilder<Variacao> e)
    {
        e.ToTable("Variacoes");
        e.Property(x => x.Cor).HasMaxLength(60);
        e.Property(x => x.Tamanho).HasMaxLength(60); // cabe "Casal · 220V" (a voltagem antiga entra no tamanho)
        e.Property(x => x.Codigo).HasMaxLength(60);
        e.Property(x => x.FotoUrl).HasMaxLength(500);
        // Uma cor/tamanho por produto; NULLS NOT DISTINCT faz valer também para a variação padrão (sem cor nem tamanho).
        e.HasIndex(x => new { x.ProdutoId, x.Cor, x.Tamanho }).IsUnique().AreNullsDistinct(false);
        e.HasIndex(x => new { x.LojaId, x.Codigo }).IsUnique().HasFilter("\"Codigo\" IS NOT NULL");
        e.Ignore(x => x.Preco);
        e.Ignore(x => x.EhPadrao);
        e.Ignore(x => x.Descricao);
        e.Ignore(x => x.NomeCompleto);
        e.Ignore(x => x.PodeVender);
        e.ToTable(t => t.HasCheckConstraint("CK_Variacoes_Preco", "\"PrecoProprio\" IS NULL OR \"PrecoProprio\" > 0"));
    }
}

internal class LocalEstoqueConfig : IEntityTypeConfiguration<LocalEstoque>
{
    public void Configure(EntityTypeBuilder<LocalEstoque> e)
    {
        e.Property(x => x.Nome).HasMaxLength(100).IsRequired();
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ResponsavelId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.LojaId, x.ResponsavelId }).IsUnique().HasFilter("\"ResponsavelId\" IS NOT NULL"); // um estoque por vendedor
        e.HasIndex(x => x.LojaId).IsUnique().HasFilter("\"Tipo\" = 'Avariados'").HasDatabaseName("IX_LocaisEstoque_UmAvariadosPorLoja");
        e.ToTable(t => t.HasCheckConstraint("CK_LocaisEstoque_Responsavel",
            "(\"Tipo\" = 'Vendedor') = (\"ResponsavelId\" IS NOT NULL)"));
    }
}

internal class TransferenciaConfig : IEntityTypeConfiguration<Transferencia>
{
    public void Configure(EntityTypeBuilder<Transferencia> e)
    {
        e.Property(x => x.RealizadaEm).HasColumnType("timestamp with time zone");
        e.HasOne<LocalEstoque>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.OrigemId }).HasPrincipalKey(l => new { l.LojaId, l.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<LocalEstoque>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.DestinoId }).HasPrincipalKey(l => new { l.LojaId, l.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.RealizadaPorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.ToTable(t => t.HasCheckConstraint("CK_Transferencias_Locais", "\"OrigemId\" <> \"DestinoId\""));
    }
}

internal class MovimentoEstoqueConfig : IEntityTypeConfiguration<MovimentoEstoque>
{
    public void Configure(EntityTypeBuilder<MovimentoEstoque> e)
    {
        e.HasOne<Variacao>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.VariacaoId }).HasPrincipalKey(v => new { v.LojaId, v.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<LocalEstoque>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.LocalId }).HasPrincipalKey(l => new { l.LojaId, l.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<ItemVenda>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ItemVendaId }).HasPrincipalKey(i => new { i.LojaId, i.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Acerto>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.AcertoId }).HasPrincipalKey(a => new { a.LojaId, a.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Ocorrencia>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.OcorrenciaId }).HasPrincipalKey(o => new { o.LojaId, o.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Transferencia>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.TransferenciaId }).HasPrincipalKey(t => new { t.LojaId, t.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.UsuarioId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => x.ItemVendaId).IsUnique().HasFilter("\"ItemVendaId\" IS NOT NULL"); // uma saída por item
        e.HasIndex(x => new { x.LojaId, x.LocalId, x.VariacaoId }); // soma do saldo
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_MovimentosEstoque_Quantidade", "\"Quantidade\" <> 0");
            t.HasCheckConstraint("CK_MovimentosEstoque_UmaOrigem",
                "num_nonnulls(\"ItemVendaId\", \"AcertoId\", \"OcorrenciaId\", \"TransferenciaId\") <= 1");
        });
    }
}

// ---------------------------------------------------------------- Vendas e cobrança

internal class VendaConfig : IEntityTypeConfiguration<Venda>
{
    public void Configure(EntityTypeBuilder<Venda> e)
    {
        e.Property(x => x.CriadaEm).HasColumnType("timestamp with time zone");
        e.Property(x => x.AssinaturaClienteUrl).HasMaxLength(500);
        e.HasOne<Cliente>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ClienteId }).HasPrincipalKey(c => new { c.LojaId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.Acerto).WithOne()
            .HasForeignKey<Acerto>(a => new { a.LojaId, a.VendaId }).HasPrincipalKey<Venda>(v => new { v.LojaId, v.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.LojaId, x.PrevisaoAcerto }).HasFilter("\"PrevisaoAcerto\" IS NOT NULL"); // acertos a fazer
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.VendedorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasMany(x => x.Itens).WithOne()
            .HasForeignKey(i => new { i.LojaId, i.VendaId }).HasPrincipalKey(v => new { v.LojaId, v.Id })
            .OnDelete(DeleteBehavior.Cascade);
        e.HasMany(x => x.Parcelas).WithOne()
            .HasForeignKey(p => new { p.LojaId, p.VendaId }).HasPrincipalKey(v => new { v.LojaId, v.Id })
            .OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.Navigation(x => x.Parcelas).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.Ignore(x => x.Total);
        e.Ignore(x => x.ValorParcelado);
        e.Ignore(x => x.Situacao);
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Vendas_Entrada", "\"Entrada\" >= 0");
            // Consignado tem data de acerto e não tem entrada; crediário é o contrário.
            t.HasCheckConstraint("CK_Vendas_Modalidade",
                "(\"Modalidade\" = 'Consignado' AND \"PrevisaoAcerto\" IS NOT NULL AND \"Entrada\" = 0) OR " +
                "(\"Modalidade\" = 'Crediario' AND \"PrevisaoAcerto\" IS NULL)");
        });
    }
}

internal class AcertoConfig : IEntityTypeConfiguration<Acerto>
{
    public void Configure(EntityTypeBuilder<Acerto> e)
    {
        e.Property(x => x.RealizadoEm).HasColumnType("timestamp with time zone");
        e.Property(x => x.AssinaturaClienteUrl).HasMaxLength(500);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.RealizadoPorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasMany(x => x.Itens).WithOne()
            .HasForeignKey(i => new { i.LojaId, i.AcertoId }).HasPrincipalKey(a => new { a.LojaId, a.Id })
            .OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.Ignore(x => x.ValorVendido);
        e.Ignore(x => x.ValorAPagar);
        e.Ignore(x => x.Eficiencia);
        e.ToTable(t => t.HasCheckConstraint("CK_Acertos_Desconto", "\"Desconto\" >= 0"));
    }
}

internal class AcertoItemConfig : IEntityTypeConfiguration<AcertoItem>
{
    public void Configure(EntityTypeBuilder<AcertoItem> e)
    {
        e.ToTable("AcertosItens");
        e.HasOne(x => x.Item).WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ItemVendaId }).HasPrincipalKey(i => new { i.LojaId, i.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.AcertoId, x.ItemVendaId }).IsUnique();
        e.Ignore(x => x.QuantidadeDevolvida);
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_AcertosItens_Vendida", "\"QuantidadeVendida\" >= 0");
            t.HasCheckConstraint("CK_AcertosItens_Brinde", "\"QuantidadeBrinde\" >= 0");
        });
    }
}

internal class ItemVendaConfig : IEntityTypeConfiguration<ItemVenda>
{
    public void Configure(EntityTypeBuilder<ItemVenda> e)
    {
        e.HasOne<Variacao>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.VariacaoId }).HasPrincipalKey(v => new { v.LojaId, v.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasMany(x => x.Ocorrencias).WithOne()
            .HasForeignKey(o => new { o.LojaId, o.ItemVendaId }).HasPrincipalKey(i => new { i.LojaId, i.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.Navigation(x => x.Ocorrencias).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.HasIndex(x => new { x.VendaId, x.VariacaoId }).IsUnique();
        e.Ignore(x => x.Subtotal);
        e.Ignore(x => x.QuantidadeDevolvida);
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_ItensVenda_Quantidade", "\"Quantidade\" > 0");
            t.HasCheckConstraint("CK_ItensVenda_Preco", "\"PrecoUnitario\" > 0");
        });
    }
}

internal class ParcelaConfig : IEntityTypeConfiguration<Parcela>
{
    public void Configure(EntityTypeBuilder<Parcela> e)
    {
        e.HasMany(x => x.Pagamentos).WithOne()
            .HasForeignKey(p => new { p.LojaId, p.ParcelaId }).HasPrincipalKey(p => new { p.LojaId, p.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.Navigation(x => x.Pagamentos).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.HasMany(x => x.Descontos).WithOne()
            .HasForeignKey(d => new { d.LojaId, d.ParcelaId }).HasPrincipalKey(p => new { p.LojaId, p.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.Navigation(x => x.Descontos).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.Property(x => x.PerdaRegistradaEm).HasColumnType("timestamp with time zone");
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.PerdaRegistradaPorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.VendaId, x.Numero }).IsUnique();
        e.HasIndex(x => new { x.LojaId, x.Vencimento }); // rota do dia e atrasadas
        e.Ignore(x => x.ValorPago);
        e.Ignore(x => x.ValorDescontado);
        e.Ignore(x => x.Saldo);
        e.Ignore(x => x.Perdida);
        e.Ignore(x => x.Status);
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Parcelas_Valor", "\"Valor\" > 0");
            t.HasCheckConstraint("CK_Parcelas_Numero", "\"Numero\" BETWEEN 1 AND 12");
            t.HasCheckConstraint("CK_Parcelas_Perda", "(\"PerdaRegistradaEm\" IS NULL) = (\"PerdaRegistradaPorId\" IS NULL)");
        });
    }
}

internal class DescontoParcelaConfig : IEntityTypeConfiguration<DescontoParcela>
{
    public void Configure(EntityTypeBuilder<DescontoParcela> e)
    {
        e.ToTable("DescontosParcela");
        e.Property(x => x.Motivo).HasMaxLength(300).IsRequired();
        e.Property(x => x.ConcedidoEm).HasColumnType("timestamp with time zone");
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ConcedidoPorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.ToTable(t => t.HasCheckConstraint("CK_DescontosParcela_Valor", "\"Valor\" > 0"));
    }
}

internal class PagamentoConfig : IEntityTypeConfiguration<Pagamento>
{
    public void Configure(EntityTypeBuilder<Pagamento> e)
    {
        e.Property(x => x.RecebidoEm).HasColumnType("timestamp with time zone");
        e.Property(x => x.FotoReciboUrl).HasMaxLength(500);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.RecebidoPorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.ToTable(t => t.HasCheckConstraint("CK_Pagamentos_Valor", "\"Valor\" > 0")); // RN-25
    }
}

// ---------------------------------------------------------------- Trocas e devoluções

internal class OcorrenciaConfig : IEntityTypeConfiguration<Ocorrencia>
{
    public void Configure(EntityTypeBuilder<Ocorrencia> e)
    {
        e.Property(x => x.Motivo).HasMaxLength(500).IsRequired();
        e.Property(x => x.FotoUrl).HasMaxLength(500);
        e.Property(x => x.RegistradaEm).HasColumnType("timestamp with time zone");
        e.HasOne<Variacao>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.VariacaoNovaId }).HasPrincipalKey(v => new { v.LojaId, v.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.RegistradaPorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Ocorrencias_Quantidade", "\"Quantidade\" > 0");
            t.HasCheckConstraint("CK_Ocorrencias_Valor", "\"Valor\" >= 0");
            t.HasCheckConstraint("CK_Ocorrencias_VariacaoNova",
                "(\"VariacaoNovaId\" IS NOT NULL) = (\"Tipo\" = 'TrocaOutroProduto')");
        });
    }
}

internal class CreditoConfig : IEntityTypeConfiguration<Credito>
{
    public void Configure(EntityTypeBuilder<Credito> e)
    {
        e.HasOne<Cliente>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ClienteId }).HasPrincipalKey(c => new { c.LojaId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Ocorrencia>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.OcorrenciaId }).HasPrincipalKey(o => new { o.LojaId, o.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Venda>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.UsadoNaVendaId }).HasPrincipalKey(v => new { v.LojaId, v.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => x.OcorrenciaId).IsUnique().HasFilter("\"OcorrenciaId\" IS NOT NULL");
        e.Ignore(x => x.Disponivel);
        e.ToTable(t => t.HasCheckConstraint("CK_Creditos_Valor", "\"Valor\" > 0"));
    }
}

// ---------------------------------------------------------------- Rota

internal class RotaConfig : IEntityTypeConfiguration<Rota>
{
    public void Configure(EntityTypeBuilder<Rota> e)
    {
        e.Property(x => x.GeradaEm).HasColumnType("timestamp with time zone");
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.VendedorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasMany(x => x.Paradas).WithOne()
            .HasForeignKey(p => new { p.LojaId, p.RotaId }).HasPrincipalKey(r => new { r.LojaId, r.Id })
            .OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.Paradas).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.HasIndex(x => new { x.VendedorId, x.Data }).IsUnique(); // uma rota por vendedor por dia
        e.ToTable(t => t.HasCheckConstraint("CK_Rotas_Distancia", "\"DistanciaKm\" >= 0"));
    }
}

internal class ParadaRotaConfig : IEntityTypeConfiguration<ParadaRota>
{
    public void Configure(EntityTypeBuilder<ParadaRota> e)
    {
        e.HasOne<Cliente>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ClienteId }).HasPrincipalKey(c => new { c.LojaId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.RotaId, x.Ordem }).IsUnique();
        e.HasIndex(x => new { x.RotaId, x.ClienteId }).IsUnique(); // RN-34
        e.ToTable(t => t.HasCheckConstraint("CK_ParadasRota_Ordem", "\"Ordem\" >= 1"));
    }
}

internal class VisitaConfig : IEntityTypeConfiguration<Visita>
{
    public void Configure(EntityTypeBuilder<Visita> e)
    {
        e.Property(x => x.RealizadaEm).HasColumnType("timestamp with time zone");
        e.Property(x => x.Observacao).HasMaxLength(500);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.VendedorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Cliente>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ClienteId }).HasPrincipalKey(c => new { c.LojaId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<ParadaRota>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ParadaRotaId }).HasPrincipalKey(p => new { p.LojaId, p.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.LojaId, x.ClienteId, x.RealizadaEm }); // histórico do cliente
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Visitas_Localizacao", "(\"Latitude\" IS NULL) = (\"Longitude\" IS NULL)");
            t.HasCheckConstraint("CK_Visitas_Prazo", "\"Resultado\" <> 'PediuPrazo' OR \"VoltarEm\" IS NOT NULL");
        });
    }
}

// ---------------------------------------------------------------- Operação do vendedor

internal class LembreteConfig : IEntityTypeConfiguration<Lembrete>
{
    public void Configure(EntityTypeBuilder<Lembrete> e)
    {
        e.Property(x => x.Texto).HasMaxLength(500).IsRequired();
        e.Property(x => x.Quando).HasColumnType("timestamp with time zone");
        e.Property(x => x.ConcluidoEm).HasColumnType("timestamp with time zone");
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.UsuarioId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Cliente>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ClienteId }).HasPrincipalKey(c => new { c.LojaId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Parcela>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ParcelaId }).HasPrincipalKey(p => new { p.LojaId, p.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.UsuarioId, x.Quando }).HasFilter("\"ConcluidoEm\" IS NULL"); // agenda pendente
    }
}

internal class CategoriaDespesaConfig : IEntityTypeConfiguration<CategoriaDespesa>
{
    public void Configure(EntityTypeBuilder<CategoriaDespesa> e)
    {
        e.ToTable("CategoriasDespesa");
        e.Property(x => x.Nome).HasMaxLength(100).IsRequired();
        e.HasIndex(x => new { x.LojaId, x.Nome }).IsUnique();
    }
}

internal class DespesaConfig : IEntityTypeConfiguration<Despesa>
{
    public void Configure(EntityTypeBuilder<Despesa> e)
    {
        e.Property(x => x.Descricao).HasMaxLength(300);
        e.Property(x => x.FotoComprovanteUrl).HasMaxLength(500);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.UsuarioId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<CategoriaDespesa>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.CategoriaId }).HasPrincipalKey(c => new { c.LojaId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.LojaId, x.UsuarioId, x.Data });
        e.ToTable(t => t.HasCheckConstraint("CK_Despesas_Valor", "\"Valor\" > 0"));
    }
}

internal class FechamentoConfig : IEntityTypeConfiguration<Fechamento>
{
    public void Configure(EntityTypeBuilder<Fechamento> e)
    {
        e.Property(x => x.FechadoEm).HasColumnType("timestamp with time zone");
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.VendedorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.FechadoPorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.VendedorId, x.Fim });
        e.ToTable(t => t.HasCheckConstraint("CK_Fechamentos_Periodo", "\"Fim\" >= \"Inicio\""));
    }
}
