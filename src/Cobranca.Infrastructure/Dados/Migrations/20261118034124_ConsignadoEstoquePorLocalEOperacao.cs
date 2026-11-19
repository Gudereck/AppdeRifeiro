using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cobranca.Infrastructure.Dados.Migrations
{
    /// <inheritdoc />
    public partial class ConsignadoEstoquePorLocalEOperacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_MovimentosEstoque_LojaId_ProdutoId_Local",
                table: "MovimentosEstoque");

            migrationBuilder.DropColumn(
                name: "Local",
                table: "MovimentosEstoque");

            migrationBuilder.RenameColumn(
                name: "Frequencia",
                table: "Vendas",
                newName: "Modalidade");

            migrationBuilder.AddColumn<string>(
                name: "AssinaturaClienteUrl",
                table: "Vendas",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PrevisaoAcerto",
                table: "Vendas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChavePix",
                table: "Usuarios",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PerdaRegistradaEm",
                table: "Parcelas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PerdaRegistradaPorId",
                table: "Parcelas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Forma",
                table: "Pagamentos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "AcertoId",
                table: "MovimentosEstoque",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LocalId",
                table: "MovimentosEstoque",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "TransferenciaId",
                table: "MovimentosEstoque",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChavePix",
                table: "Lojas",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Cpf",
                table: "Clientes",
                type: "character(11)",
                fixedLength: true,
                maxLength: 11,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Acertos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VendaId = table.Column<Guid>(type: "uuid", nullable: false),
                    RealizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RealizadoPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Desconto = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    AssinaturaClienteUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Acertos", x => x.Id);
                    table.UniqueConstraint("AK_Acertos_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_Acertos_Desconto", "\"Desconto\" >= 0");
                    table.ForeignKey(
                        name: "FK_Acertos_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Acertos_Usuarios_LojaId_RealizadoPorId",
                        columns: x => new { x.LojaId, x.RealizadoPorId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Acertos_Vendas_LojaId_VendaId",
                        columns: x => new { x.LojaId, x.VendaId },
                        principalTable: "Vendas",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CategoriasDespesa",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoriasDespesa", x => x.Id);
                    table.UniqueConstraint("AK_CategoriasDespesa_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.ForeignKey(
                        name: "FK_CategoriasDespesa_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DescontosParcela",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ParcelaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    ConcedidoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ConcedidoPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DescontosParcela", x => x.Id);
                    table.UniqueConstraint("AK_DescontosParcela_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_DescontosParcela_Valor", "\"Valor\" > 0");
                    table.ForeignKey(
                        name: "FK_DescontosParcela_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DescontosParcela_Parcelas_LojaId_ParcelaId",
                        columns: x => new { x.LojaId, x.ParcelaId },
                        principalTable: "Parcelas",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DescontosParcela_Usuarios_LojaId_ConcedidoPorId",
                        columns: x => new { x.LojaId, x.ConcedidoPorId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Fechamentos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VendedorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    Fim = table.Column<DateOnly>(type: "date", nullable: false),
                    FechadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FechadoPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Fechamentos", x => x.Id);
                    table.UniqueConstraint("AK_Fechamentos_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_Fechamentos_Periodo", "\"Fim\" >= \"Inicio\"");
                    table.ForeignKey(
                        name: "FK_Fechamentos_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fechamentos_Usuarios_LojaId_FechadoPorId",
                        columns: x => new { x.LojaId, x.FechadoPorId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Fechamentos_Usuarios_LojaId_VendedorId",
                        columns: x => new { x.LojaId, x.VendedorId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Lembretes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uuid", nullable: true),
                    ParcelaId = table.Column<Guid>(type: "uuid", nullable: true),
                    Quando = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Texto = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ConcluidoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lembretes", x => x.Id);
                    table.UniqueConstraint("AK_Lembretes_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.ForeignKey(
                        name: "FK_Lembretes_Clientes_LojaId_ClienteId",
                        columns: x => new { x.LojaId, x.ClienteId },
                        principalTable: "Clientes",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Lembretes_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Lembretes_Parcelas_LojaId_ParcelaId",
                        columns: x => new { x.LojaId, x.ParcelaId },
                        principalTable: "Parcelas",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Lembretes_Usuarios_LojaId_UsuarioId",
                        columns: x => new { x.LojaId, x.UsuarioId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LocaisEstoque",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ResponsavelId = table.Column<Guid>(type: "uuid", nullable: true),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocaisEstoque", x => x.Id);
                    table.UniqueConstraint("AK_LocaisEstoque_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_LocaisEstoque_Responsavel", "(\"Tipo\" = 'Vendedor') = (\"ResponsavelId\" IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_LocaisEstoque_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_LocaisEstoque_Usuarios_LojaId_ResponsavelId",
                        columns: x => new { x.LojaId, x.ResponsavelId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Visitas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VendedorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParadaRotaId = table.Column<Guid>(type: "uuid", nullable: true),
                    RealizadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Latitude = table.Column<double>(type: "double precision", nullable: true),
                    Longitude = table.Column<double>(type: "double precision", nullable: true),
                    Resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Observacao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    VoltarEm = table.Column<DateOnly>(type: "date", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Visitas", x => x.Id);
                    table.UniqueConstraint("AK_Visitas_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_Visitas_Localizacao", "(\"Latitude\" IS NULL) = (\"Longitude\" IS NULL)");
                    table.CheckConstraint("CK_Visitas_Prazo", "\"Resultado\" <> 'PediuPrazo' OR \"VoltarEm\" IS NOT NULL");
                    table.ForeignKey(
                        name: "FK_Visitas_Clientes_LojaId_ClienteId",
                        columns: x => new { x.LojaId, x.ClienteId },
                        principalTable: "Clientes",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Visitas_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Visitas_ParadasRota_LojaId_ParadaRotaId",
                        columns: x => new { x.LojaId, x.ParadaRotaId },
                        principalTable: "ParadasRota",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Visitas_Usuarios_LojaId_VendedorId",
                        columns: x => new { x.LojaId, x.VendedorId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AcertosItens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AcertoId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemVendaId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuantidadeVendida = table.Column<int>(type: "integer", nullable: false),
                    QuantidadeBrinde = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcertosItens", x => x.Id);
                    table.UniqueConstraint("AK_AcertosItens_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_AcertosItens_Brinde", "\"QuantidadeBrinde\" >= 0");
                    table.CheckConstraint("CK_AcertosItens_Vendida", "\"QuantidadeVendida\" >= 0");
                    table.ForeignKey(
                        name: "FK_AcertosItens_Acertos_LojaId_AcertoId",
                        columns: x => new { x.LojaId, x.AcertoId },
                        principalTable: "Acertos",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AcertosItens_ItensVenda_LojaId_ItemVendaId",
                        columns: x => new { x.LojaId, x.ItemVendaId },
                        principalTable: "ItensVenda",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AcertosItens_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Despesas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoriaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    Descricao = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    FotoComprovanteUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Despesas", x => x.Id);
                    table.UniqueConstraint("AK_Despesas_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_Despesas_Valor", "\"Valor\" > 0");
                    table.ForeignKey(
                        name: "FK_Despesas_CategoriasDespesa_LojaId_CategoriaId",
                        columns: x => new { x.LojaId, x.CategoriaId },
                        principalTable: "CategoriasDespesa",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Despesas_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Despesas_Usuarios_LojaId_UsuarioId",
                        columns: x => new { x.LojaId, x.UsuarioId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Transferencias",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrigemId = table.Column<Guid>(type: "uuid", nullable: false),
                    DestinoId = table.Column<Guid>(type: "uuid", nullable: false),
                    RealizadaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RealizadaPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Transferencias", x => x.Id);
                    table.UniqueConstraint("AK_Transferencias_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_Transferencias_Locais", "\"OrigemId\" <> \"DestinoId\"");
                    table.ForeignKey(
                        name: "FK_Transferencias_LocaisEstoque_LojaId_DestinoId",
                        columns: x => new { x.LojaId, x.DestinoId },
                        principalTable: "LocaisEstoque",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transferencias_LocaisEstoque_LojaId_OrigemId",
                        columns: x => new { x.LojaId, x.OrigemId },
                        principalTable: "LocaisEstoque",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transferencias_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Transferencias_Usuarios_LojaId_RealizadaPorId",
                        columns: x => new { x.LojaId, x.RealizadaPorId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vendas_LojaId_PrevisaoAcerto",
                table: "Vendas",
                columns: new[] { "LojaId", "PrevisaoAcerto" },
                filter: "\"PrevisaoAcerto\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_Modalidade",
                table: "Vendas",
                sql: "(\"Modalidade\" = 'Consignado' AND \"PrevisaoAcerto\" IS NOT NULL AND \"Entrada\" = 0) OR (\"Modalidade\" = 'Crediario' AND \"PrevisaoAcerto\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Parcelas_LojaId_PerdaRegistradaPorId",
                table: "Parcelas",
                columns: new[] { "LojaId", "PerdaRegistradaPorId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Parcelas_Perda",
                table: "Parcelas",
                sql: "(\"PerdaRegistradaEm\" IS NULL) = (\"PerdaRegistradaPorId\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_AcertoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "AcertoId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_LocalId_ProdutoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "LocalId", "ProdutoId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_ProdutoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "ProdutoId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_TransferenciaId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "TransferenciaId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MovimentosEstoque_UmaOrigem",
                table: "MovimentosEstoque",
                sql: "num_nonnulls(\"ItemVendaId\", \"AcertoId\", \"OcorrenciaId\", \"TransferenciaId\") <= 1");

            migrationBuilder.CreateIndex(
                name: "IX_Clientes_LojaId_Cpf",
                table: "Clientes",
                columns: new[] { "LojaId", "Cpf" },
                unique: true,
                filter: "\"Cpf\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Acertos_LojaId_RealizadoPorId",
                table: "Acertos",
                columns: new[] { "LojaId", "RealizadoPorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Acertos_LojaId_VendaId",
                table: "Acertos",
                columns: new[] { "LojaId", "VendaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AcertosItens_AcertoId_ItemVendaId",
                table: "AcertosItens",
                columns: new[] { "AcertoId", "ItemVendaId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AcertosItens_LojaId_AcertoId",
                table: "AcertosItens",
                columns: new[] { "LojaId", "AcertoId" });

            migrationBuilder.CreateIndex(
                name: "IX_AcertosItens_LojaId_ItemVendaId",
                table: "AcertosItens",
                columns: new[] { "LojaId", "ItemVendaId" });

            migrationBuilder.CreateIndex(
                name: "IX_CategoriasDespesa_LojaId_Nome",
                table: "CategoriasDespesa",
                columns: new[] { "LojaId", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DescontosParcela_LojaId_ConcedidoPorId",
                table: "DescontosParcela",
                columns: new[] { "LojaId", "ConcedidoPorId" });

            migrationBuilder.CreateIndex(
                name: "IX_DescontosParcela_LojaId_ParcelaId",
                table: "DescontosParcela",
                columns: new[] { "LojaId", "ParcelaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Despesas_LojaId_CategoriaId",
                table: "Despesas",
                columns: new[] { "LojaId", "CategoriaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Despesas_LojaId_UsuarioId_Data",
                table: "Despesas",
                columns: new[] { "LojaId", "UsuarioId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_Fechamentos_LojaId_FechadoPorId",
                table: "Fechamentos",
                columns: new[] { "LojaId", "FechadoPorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fechamentos_LojaId_VendedorId",
                table: "Fechamentos",
                columns: new[] { "LojaId", "VendedorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Fechamentos_VendedorId_Fim",
                table: "Fechamentos",
                columns: new[] { "VendedorId", "Fim" });

            migrationBuilder.CreateIndex(
                name: "IX_Lembretes_LojaId_ClienteId",
                table: "Lembretes",
                columns: new[] { "LojaId", "ClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_Lembretes_LojaId_ParcelaId",
                table: "Lembretes",
                columns: new[] { "LojaId", "ParcelaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Lembretes_LojaId_UsuarioId",
                table: "Lembretes",
                columns: new[] { "LojaId", "UsuarioId" });

            migrationBuilder.CreateIndex(
                name: "IX_Lembretes_UsuarioId_Quando",
                table: "Lembretes",
                columns: new[] { "UsuarioId", "Quando" },
                filter: "\"ConcluidoEm\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LocaisEstoque_LojaId_ResponsavelId",
                table: "LocaisEstoque",
                columns: new[] { "LojaId", "ResponsavelId" },
                unique: true,
                filter: "\"ResponsavelId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_LocaisEstoque_UmAvariadosPorLoja",
                table: "LocaisEstoque",
                column: "LojaId",
                unique: true,
                filter: "\"Tipo\" = 'Avariados'");

            migrationBuilder.CreateIndex(
                name: "IX_Transferencias_LojaId_DestinoId",
                table: "Transferencias",
                columns: new[] { "LojaId", "DestinoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Transferencias_LojaId_OrigemId",
                table: "Transferencias",
                columns: new[] { "LojaId", "OrigemId" });

            migrationBuilder.CreateIndex(
                name: "IX_Transferencias_LojaId_RealizadaPorId",
                table: "Transferencias",
                columns: new[] { "LojaId", "RealizadaPorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Visitas_LojaId_ClienteId_RealizadaEm",
                table: "Visitas",
                columns: new[] { "LojaId", "ClienteId", "RealizadaEm" });

            migrationBuilder.CreateIndex(
                name: "IX_Visitas_LojaId_ParadaRotaId",
                table: "Visitas",
                columns: new[] { "LojaId", "ParadaRotaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Visitas_LojaId_VendedorId",
                table: "Visitas",
                columns: new[] { "LojaId", "VendedorId" });

            migrationBuilder.AddForeignKey(
                name: "FK_MovimentosEstoque_Acertos_LojaId_AcertoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "AcertoId" },
                principalTable: "Acertos",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MovimentosEstoque_LocaisEstoque_LojaId_LocalId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "LocalId" },
                principalTable: "LocaisEstoque",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MovimentosEstoque_Transferencias_LojaId_TransferenciaId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "TransferenciaId" },
                principalTable: "Transferencias",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Parcelas_Usuarios_LojaId_PerdaRegistradaPorId",
                table: "Parcelas",
                columns: new[] { "LojaId", "PerdaRegistradaPorId" },
                principalTable: "Usuarios",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_MovimentosEstoque_Acertos_LojaId_AcertoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropForeignKey(
                name: "FK_MovimentosEstoque_LocaisEstoque_LojaId_LocalId",
                table: "MovimentosEstoque");

            migrationBuilder.DropForeignKey(
                name: "FK_MovimentosEstoque_Transferencias_LojaId_TransferenciaId",
                table: "MovimentosEstoque");

            migrationBuilder.DropForeignKey(
                name: "FK_Parcelas_Usuarios_LojaId_PerdaRegistradaPorId",
                table: "Parcelas");

            migrationBuilder.DropTable(
                name: "AcertosItens");

            migrationBuilder.DropTable(
                name: "DescontosParcela");

            migrationBuilder.DropTable(
                name: "Despesas");

            migrationBuilder.DropTable(
                name: "Fechamentos");

            migrationBuilder.DropTable(
                name: "Lembretes");

            migrationBuilder.DropTable(
                name: "Transferencias");

            migrationBuilder.DropTable(
                name: "Visitas");

            migrationBuilder.DropTable(
                name: "Acertos");

            migrationBuilder.DropTable(
                name: "CategoriasDespesa");

            migrationBuilder.DropTable(
                name: "LocaisEstoque");

            migrationBuilder.DropIndex(
                name: "IX_Vendas_LojaId_PrevisaoAcerto",
                table: "Vendas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Vendas_Modalidade",
                table: "Vendas");

            migrationBuilder.DropIndex(
                name: "IX_Parcelas_LojaId_PerdaRegistradaPorId",
                table: "Parcelas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Parcelas_Perda",
                table: "Parcelas");

            migrationBuilder.DropIndex(
                name: "IX_MovimentosEstoque_LojaId_AcertoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropIndex(
                name: "IX_MovimentosEstoque_LojaId_LocalId_ProdutoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropIndex(
                name: "IX_MovimentosEstoque_LojaId_ProdutoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropIndex(
                name: "IX_MovimentosEstoque_LojaId_TransferenciaId",
                table: "MovimentosEstoque");

            migrationBuilder.DropCheckConstraint(
                name: "CK_MovimentosEstoque_UmaOrigem",
                table: "MovimentosEstoque");

            migrationBuilder.DropIndex(
                name: "IX_Clientes_LojaId_Cpf",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "AssinaturaClienteUrl",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "PrevisaoAcerto",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "ChavePix",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "PerdaRegistradaEm",
                table: "Parcelas");

            migrationBuilder.DropColumn(
                name: "PerdaRegistradaPorId",
                table: "Parcelas");

            migrationBuilder.DropColumn(
                name: "Forma",
                table: "Pagamentos");

            migrationBuilder.DropColumn(
                name: "AcertoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropColumn(
                name: "LocalId",
                table: "MovimentosEstoque");

            migrationBuilder.DropColumn(
                name: "TransferenciaId",
                table: "MovimentosEstoque");

            migrationBuilder.DropColumn(
                name: "ChavePix",
                table: "Lojas");

            migrationBuilder.DropColumn(
                name: "Cpf",
                table: "Clientes");

            migrationBuilder.RenameColumn(
                name: "Modalidade",
                table: "Vendas",
                newName: "Frequencia");

            migrationBuilder.AddColumn<string>(
                name: "Local",
                table: "MovimentosEstoque",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_ProdutoId_Local",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "ProdutoId", "Local" });
        }
    }
}
