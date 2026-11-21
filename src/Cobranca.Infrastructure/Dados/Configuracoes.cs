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
        e.HasMany(x => x.Variacoes).WithOne()
            .HasForeignKey(v => new { v.LojaId, v.ProdutoId }).HasPrincipalKey(p => new { p.LojaId, p.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.Navigation(x => x.Variacoes).UsePropertyAccessMode(PropertyAccessMode.Field);
        e.Ignore(x => x.VariacaoUnica);
        e.Ignore(x => x.PrecoAPartirDe);
    }
}

internal class VariacaoConfig : IEntityTypeConfiguration<Variacao>
{
    public void Configure(EntityTypeBuilder<Variacao> e)
    {
        // Vazio (e não nulo) quando não se aplica, para o índice único comparar direito.
        e.Property(x => x.Cor).HasMaxLength(Variacao.TamanhoMaximoTexto).IsRequired().HasDefaultValue("");
        e.Property(x => x.Tamanho).HasMaxLength(Variacao.TamanhoMaximoTexto).IsRequired().HasDefaultValue("");
        e.Property(x => x.Voltagem).HasMaxLength(Variacao.TamanhoMaximoTexto).IsRequired().HasDefaultValue("");
        // (LojaId, ProdutoId, Id): estoque e itens apontam para cá, e o banco garante que variação e produto combinam.
        e.HasAlternateKey(x => new { x.LojaId, x.ProdutoId, x.Id });
        e.HasIndex(x => new { x.ProdutoId, x.Cor, x.Tamanho, x.Voltagem }).IsUnique();
        e.Ignore(x => x.Descricao);
        e.Ignore(x => x.EhPadrao);
        e.ToTable(t => t.HasCheckConstraint("CK_Variacoes_Preco", "\"Preco\" > 0")); // RN-09
    }
}

internal class MovimentoEstoqueConfig : IEntityTypeConfiguration<MovimentoEstoque>
{
    public void Configure(EntityTypeBuilder<MovimentoEstoque> e)
    {
        e.HasOne<Variacao>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ProdutoId, x.VariacaoId }).HasPrincipalKey(v => new { v.LojaId, v.ProdutoId, v.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<ItemVenda>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ItemVendaId }).HasPrincipalKey(i => new { i.LojaId, i.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Ocorrencia>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.OcorrenciaId }).HasPrincipalKey(o => new { o.LojaId, o.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.UsuarioId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => x.ItemVendaId).IsUnique().HasFilter("\"ItemVendaId\" IS NOT NULL"); // uma saída por item
        e.HasIndex(x => new { x.LojaId, x.ProdutoId, x.Local }); // soma do saldo do produto
        e.HasIndex(x => new { x.LojaId, x.VariacaoId, x.Local }); // e de cada variação
        e.ToTable(t => t.HasCheckConstraint("CK_MovimentosEstoque_Quantidade", "\"Quantidade\" <> 0"));
    }
}

// ---------------------------------------------------------------- Vendas e cobrança

internal class VendaConfig : IEntityTypeConfiguration<Venda>
{
    public void Configure(EntityTypeBuilder<Venda> e)
    {
        e.Property(x => x.CriadaEm).HasColumnType("timestamp with time zone");
        e.HasOne<Cliente>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ClienteId }).HasPrincipalKey(c => new { c.LojaId, c.Id })
            .OnDelete(DeleteBehavior.Restrict);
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
        e.ToTable(t => t.HasCheckConstraint("CK_Vendas_Entrada", "\"Entrada\" >= 0"));
    }
}

internal class ItemVendaConfig : IEntityTypeConfiguration<ItemVenda>
{
    public void Configure(EntityTypeBuilder<ItemVenda> e)
    {
        e.HasOne<Variacao>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.ProdutoId, x.VariacaoId }).HasPrincipalKey(v => new { v.LojaId, v.ProdutoId, v.Id })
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
        e.HasIndex(x => new { x.VendaId, x.Numero }).IsUnique();
        e.HasIndex(x => new { x.LojaId, x.Vencimento }); // rota do dia e atrasadas
        e.Ignore(x => x.ValorPago);
        e.Ignore(x => x.Saldo);
        e.Ignore(x => x.Status);
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Parcelas_Valor", "\"Valor\" > 0");
            t.HasCheckConstraint("CK_Parcelas_Numero", "\"Numero\" BETWEEN 1 AND 12");
        });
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
            .HasForeignKey(x => new { x.LojaId, x.ProdutoNovoId, x.VariacaoNovaId }).HasPrincipalKey(v => new { v.LojaId, v.ProdutoId, v.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Usuario>().WithMany()
            .HasForeignKey(x => new { x.LojaId, x.RegistradaPorId }).HasPrincipalKey(u => new { u.LojaId, u.Id })
            .OnDelete(DeleteBehavior.Restrict);
        e.ToTable(t =>
        {
            t.HasCheckConstraint("CK_Ocorrencias_Quantidade", "\"Quantidade\" > 0");
            t.HasCheckConstraint("CK_Ocorrencias_Valor", "\"Valor\" >= 0");
            t.HasCheckConstraint("CK_Ocorrencias_ProdutoNovo",
                "(\"VariacaoNovaId\" IS NOT NULL) = (\"Tipo\" = 'TrocaOutroProduto')");
            t.HasCheckConstraint("CK_Ocorrencias_ProdutoEVariacao", "(\"ProdutoNovoId\" IS NULL) = (\"VariacaoNovaId\" IS NULL)");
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
