using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cobranca.Infrastructure.Dados.Migrations
{
    /// <inheritdoc />
    public partial class ModelagemNormalizada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(Guardar);

            migrationBuilder.DropForeignKey(
                name: "FK_Clientes_Usuarios_VendedorId",
                table: "Clientes");

            migrationBuilder.DropForeignKey(
                name: "FK_ItensVenda_Produtos_ProdutoId",
                table: "ItensVenda");

            migrationBuilder.DropForeignKey(
                name: "FK_ItensVenda_Vendas_VendaId",
                table: "ItensVenda");

            migrationBuilder.DropForeignKey(
                name: "FK_Pagamentos_Parcelas_ParcelaId",
                table: "Pagamentos");

            migrationBuilder.DropForeignKey(
                name: "FK_Pagamentos_Usuarios_RecebidoPorId",
                table: "Pagamentos");

            migrationBuilder.DropForeignKey(
                name: "FK_Parcelas_Vendas_VendaId",
                table: "Parcelas");

            migrationBuilder.DropForeignKey(
                name: "FK_Produtos_Usuarios_CadastradoPorId",
                table: "Produtos");

            migrationBuilder.DropForeignKey(
                name: "FK_Vendas_Clientes_ClienteId",
                table: "Vendas");

            migrationBuilder.DropForeignKey(
                name: "FK_Vendas_Usuarios_VendedorId",
                table: "Vendas");

            migrationBuilder.DropIndex(
                name: "IX_Vendas_ClienteId",
                table: "Vendas");

            migrationBuilder.DropIndex(
                name: "IX_Vendas_LojaId",
                table: "Vendas");

            migrationBuilder.DropIndex(
                name: "IX_Vendas_VendedorId",
                table: "Vendas");

            migrationBuilder.DropIndex(
                name: "IX_Usuarios_LojaId",
                table: "Usuarios");

            migrationBuilder.DropIndex(
                name: "IX_Produtos_CadastradoPorId",
                table: "Produtos");

            migrationBuilder.DropIndex(
                name: "IX_Produtos_LojaId",
                table: "Produtos");

            migrationBuilder.DropIndex(
                name: "IX_Parcelas_LojaId",
                table: "Parcelas");

            migrationBuilder.DropIndex(
                name: "IX_Parcelas_Vencimento",
                table: "Parcelas");

            migrationBuilder.DropIndex(
                name: "IX_Parcelas_VendaId",
                table: "Parcelas");

            migrationBuilder.DropIndex(
                name: "IX_Pagamentos_LojaId",
                table: "Pagamentos");

            migrationBuilder.DropIndex(
                name: "IX_Pagamentos_ParcelaId",
                table: "Pagamentos");

            migrationBuilder.DropIndex(
                name: "IX_Pagamentos_RecebidoPorId",
                table: "Pagamentos");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_LojaId",
                table: "ItensVenda");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_ProdutoId",
                table: "ItensVenda");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_VendaId",
                table: "ItensVenda");

            migrationBuilder.DropIndex(
                name: "IX_Clientes_LojaId",
                table: "Clientes");

            migrationBuilder.DropIndex(
                name: "IX_Clientes_VendedorId",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "Estoque",
                table: "Produtos");

            migrationBuilder.DropColumn(
                name: "QuantidadeAvariada",
                table: "Produtos");

            migrationBuilder.DropColumn(
                name: "ValorPago",
                table: "Parcelas");

            migrationBuilder.DropColumn(
                name: "FotoNotinhaUrl",
                table: "Pagamentos");

            migrationBuilder.DropColumn(
                name: "StatusAssinatura",
                table: "Lojas");

            migrationBuilder.DropColumn(
                name: "Endereco",
                table: "Clientes");

            migrationBuilder.RenameColumn(
                name: "Nome",
                table: "Lojas",
                newName: "NomeFantasia");

            migrationBuilder.AddColumn<DateTime>(
                name: "AtualizadoEm",
                table: "Vendas",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "CriadoEm",
                table: "Vendas",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Vendas",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AlterColumn<string>(
                name: "SenhaHash",
                table: "Usuarios",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<DateTime>(
                name: "AtualizadoEm",
                table: "Usuarios",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "CriadoEm",
                table: "Usuarios",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "PartidaEndereco",
                table: "Usuarios",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Usuarios",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AlterColumn<string>(
                name: "FotoUrl",
                table: "Produtos",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AtualizadoEm",
                table: "Produtos",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CategoriaId",
                table: "Produtos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CriadoEm",
                table: "Produtos",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Produtos",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<DateTime>(
                name: "AtualizadoEm",
                table: "Parcelas",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "CriadoEm",
                table: "Parcelas",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Parcelas",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<DateTime>(
                name: "AtualizadoEm",
                table: "Pagamentos",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "CriadoEm",
                table: "Pagamentos",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "FotoReciboUrl",
                table: "Pagamentos",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Pagamentos",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<string>(
                name: "Cidade",
                table: "Lojas",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "CriadaEm",
                table: "Lojas",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Documento",
                table: "Lojas",
                type: "character varying(14)",
                maxLength: 14,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Telefone",
                table: "Lojas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UF",
                table: "Lojas",
                type: "character(2)",
                fixedLength: true,
                maxLength: 2,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "AtualizadoEm",
                table: "ItensVenda",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "CriadoEm",
                table: "ItensVenda",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "ItensVenda",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<DateTime>(
                name: "AtualizadoEm",
                table: "Clientes",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Bairro",
                table: "Clientes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Cep",
                table: "Clientes",
                type: "character varying(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Cidade",
                table: "Clientes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Complemento",
                table: "Clientes",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CriadoEm",
                table: "Clientes",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<string>(
                name: "Logradouro",
                table: "Clientes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Numero",
                table: "Clientes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Referencia",
                table: "Clientes",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UF",
                table: "Clientes",
                type: "character(2)",
                fixedLength: true,
                maxLength: 2,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "Clientes",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Vendas_LojaId_Id",
                table: "Vendas",
                columns: new[] { "LojaId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Usuarios_LojaId_Id",
                table: "Usuarios",
                columns: new[] { "LojaId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Produtos_LojaId_Id",
                table: "Produtos",
                columns: new[] { "LojaId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Parcelas_LojaId_Id",
                table: "Parcelas",
                columns: new[] { "LojaId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Pagamentos_LojaId_Id",
                table: "Pagamentos",
                columns: new[] { "LojaId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_ItensVenda_LojaId_Id",
                table: "ItensVenda",
                columns: new[] { "LojaId", "Id" });

            migrationBuilder.AddUniqueConstraint(
                name: "AK_Clientes_LojaId_Id",
                table: "Clientes",
                columns: new[] { "LojaId", "Id" });

            migrationBuilder.CreateTable(
                name: "Administradores",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    SenhaHash = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Administradores", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Categorias",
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
                    table.PrimaryKey("PK_Categorias", x => x.Id);
                    table.UniqueConstraint("AK_Categorias_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.ForeignKey(
                        name: "FK_Categorias_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Ocorrencias",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemVendaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Quantidade = table.Column<int>(type: "integer", nullable: false),
                    ComDefeito = table.Column<bool>(type: "boolean", nullable: false),
                    Motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ProdutoNovoId = table.Column<Guid>(type: "uuid", nullable: true),
                    PrecoNovo = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    Acerto = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    FotoUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RegistradaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RegistradaPorId = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Ocorrencias", x => x.Id);
                    table.UniqueConstraint("AK_Ocorrencias_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_Ocorrencias_ProdutoNovo", "(\"ProdutoNovoId\" IS NOT NULL) = (\"Tipo\" = 'TrocaOutroProduto')");
                    table.CheckConstraint("CK_Ocorrencias_Quantidade", "\"Quantidade\" > 0");
                    table.CheckConstraint("CK_Ocorrencias_Valor", "\"Valor\" >= 0");
                    table.ForeignKey(
                        name: "FK_Ocorrencias_ItensVenda_LojaId_ItemVendaId",
                        columns: x => new { x.LojaId, x.ItemVendaId },
                        principalTable: "ItensVenda",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Ocorrencias_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Ocorrencias_Produtos_LojaId_ProdutoNovoId",
                        columns: x => new { x.LojaId, x.ProdutoNovoId },
                        principalTable: "Produtos",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Ocorrencias_Usuarios_LojaId_RegistradaPorId",
                        columns: x => new { x.LojaId, x.RegistradaPorId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Planos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ValorMensal = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Planos", x => x.Id);
                    table.CheckConstraint("CK_Planos_Valor", "\"ValorMensal\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "Rotas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    VendedorId = table.Column<Guid>(type: "uuid", nullable: false),
                    Data = table.Column<DateOnly>(type: "date", nullable: false),
                    GeradaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DistanciaKm = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Rotas", x => x.Id);
                    table.UniqueConstraint("AK_Rotas_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_Rotas_Distancia", "\"DistanciaKm\" >= 0");
                    table.ForeignKey(
                        name: "FK_Rotas_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Rotas_Usuarios_LojaId_VendedorId",
                        columns: x => new { x.LojaId, x.VendedorId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Creditos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uuid", nullable: false),
                    OcorrenciaId = table.Column<Guid>(type: "uuid", nullable: true),
                    Valor = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    UsadoNaVendaId = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Creditos", x => x.Id);
                    table.UniqueConstraint("AK_Creditos_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_Creditos_Valor", "\"Valor\" > 0");
                    table.ForeignKey(
                        name: "FK_Creditos_Clientes_LojaId_ClienteId",
                        columns: x => new { x.LojaId, x.ClienteId },
                        principalTable: "Clientes",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Creditos_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Creditos_Ocorrencias_LojaId_OcorrenciaId",
                        columns: x => new { x.LojaId, x.OcorrenciaId },
                        principalTable: "Ocorrencias",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Creditos_Vendas_LojaId_UsadoNaVendaId",
                        columns: x => new { x.LojaId, x.UsadoNaVendaId },
                        principalTable: "Vendas",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MovimentosEstoque",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProdutoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Local = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Quantidade = table.Column<int>(type: "integer", nullable: false),
                    ItemVendaId = table.Column<Guid>(type: "uuid", nullable: true),
                    OcorrenciaId = table.Column<Guid>(type: "uuid", nullable: true),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimentosEstoque", x => x.Id);
                    table.UniqueConstraint("AK_MovimentosEstoque_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_MovimentosEstoque_Quantidade", "\"Quantidade\" <> 0");
                    table.ForeignKey(
                        name: "FK_MovimentosEstoque_ItensVenda_LojaId_ItemVendaId",
                        columns: x => new { x.LojaId, x.ItemVendaId },
                        principalTable: "ItensVenda",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimentosEstoque_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimentosEstoque_Ocorrencias_LojaId_OcorrenciaId",
                        columns: x => new { x.LojaId, x.OcorrenciaId },
                        principalTable: "Ocorrencias",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimentosEstoque_Produtos_LojaId_ProdutoId",
                        columns: x => new { x.LojaId, x.ProdutoId },
                        principalTable: "Produtos",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MovimentosEstoque_Usuarios_LojaId_UsuarioId",
                        columns: x => new { x.LojaId, x.UsuarioId },
                        principalTable: "Usuarios",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Assinaturas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    FimTeste = table.Column<DateOnly>(type: "date", nullable: false),
                    DiaVencimento = table.Column<int>(type: "integer", nullable: false),
                    CanceladaEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Assinaturas", x => x.Id);
                    table.CheckConstraint("CK_Assinaturas_DiaVencimento", "\"DiaVencimento\" BETWEEN 1 AND 28");
                    table.CheckConstraint("CK_Assinaturas_Teste", "\"FimTeste\" >= \"Inicio\"");
                    table.ForeignKey(
                        name: "FK_Assinaturas_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Assinaturas_Planos_PlanoId",
                        column: x => x.PlanoId,
                        principalTable: "Planos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ParadasRota",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RotaId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClienteId = table.Column<Guid>(type: "uuid", nullable: false),
                    Ordem = table.Column<int>(type: "integer", nullable: false),
                    ChegadaPrevista = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParadasRota", x => x.Id);
                    table.UniqueConstraint("AK_ParadasRota_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_ParadasRota_Ordem", "\"Ordem\" >= 1");
                    table.ForeignKey(
                        name: "FK_ParadasRota_Clientes_LojaId_ClienteId",
                        columns: x => new { x.LojaId, x.ClienteId },
                        principalTable: "Clientes",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ParadasRota_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ParadasRota_Rotas_LojaId_RotaId",
                        columns: x => new { x.LojaId, x.RotaId },
                        principalTable: "Rotas",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Mensalidades",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AssinaturaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Competencia = table.Column<DateOnly>(type: "date", nullable: false),
                    Vencimento = table.Column<DateOnly>(type: "date", nullable: false),
                    Valor = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    PagaEm = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Mensalidades", x => x.Id);
                    table.CheckConstraint("CK_Mensalidades_Competencia", "EXTRACT(DAY FROM \"Competencia\") = 1");
                    table.CheckConstraint("CK_Mensalidades_Valor", "\"Valor\" >= 0");
                    table.ForeignKey(
                        name: "FK_Mensalidades_Assinaturas_AssinaturaId",
                        column: x => x.AssinaturaId,
                        principalTable: "Assinaturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Vendas_LojaId_ClienteId",
                table: "Vendas",
                columns: new[] { "LojaId", "ClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_Vendas_LojaId_VendedorId",
                table: "Vendas",
                columns: new[] { "LojaId", "VendedorId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Vendas_Entrada",
                table: "Vendas",
                sql: "\"Entrada\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Usuarios_Expediente",
                table: "Usuarios",
                sql: "\"FimExpediente\" > \"InicioExpediente\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Usuarios_Partida",
                table: "Usuarios",
                sql: "(\"PartidaLatitude\" IS NULL) = (\"PartidaLongitude\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Produtos_LojaId_CadastradoPorId",
                table: "Produtos",
                columns: new[] { "LojaId", "CadastradoPorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Produtos_LojaId_CategoriaId",
                table: "Produtos",
                columns: new[] { "LojaId", "CategoriaId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Produtos_Preco",
                table: "Produtos",
                sql: "\"Preco\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Parcelas_LojaId_Vencimento",
                table: "Parcelas",
                columns: new[] { "LojaId", "Vencimento" });

            migrationBuilder.CreateIndex(
                name: "IX_Parcelas_LojaId_VendaId",
                table: "Parcelas",
                columns: new[] { "LojaId", "VendaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Parcelas_VendaId_Numero",
                table: "Parcelas",
                columns: new[] { "VendaId", "Numero" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Parcelas_Numero",
                table: "Parcelas",
                sql: "\"Numero\" BETWEEN 1 AND 12");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Parcelas_Valor",
                table: "Parcelas",
                sql: "\"Valor\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamentos_LojaId_ParcelaId",
                table: "Pagamentos",
                columns: new[] { "LojaId", "ParcelaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Pagamentos_LojaId_RecebidoPorId",
                table: "Pagamentos",
                columns: new[] { "LojaId", "RecebidoPorId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Pagamentos_Valor",
                table: "Pagamentos",
                sql: "\"Valor\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Lojas_Documento",
                table: "Lojas",
                column: "Documento",
                unique: true,
                filter: "\"Documento\" <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Lojas_Juros",
                table: "Lojas",
                sql: "\"PercentualJurosMensal\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Lojas_MinutosPorVisita",
                table: "Lojas",
                sql: "\"MinutosPorVisita\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Lojas_Multa",
                table: "Lojas",
                sql: "\"PercentualMulta\" BETWEEN 0 AND 2");

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_LojaId_ProdutoId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "ProdutoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_LojaId_VendaId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "VendaId" });

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_VendaId_ProdutoId",
                table: "ItensVenda",
                columns: new[] { "VendaId", "ProdutoId" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ItensVenda_Preco",
                table: "ItensVenda",
                sql: "\"PrecoUnitario\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ItensVenda_Quantidade",
                table: "ItensVenda",
                sql: "\"Quantidade\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Clientes_LojaId_VendedorId",
                table: "Clientes",
                columns: new[] { "LojaId", "VendedorId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Clientes_Localizacao",
                table: "Clientes",
                sql: "(\"Latitude\" IS NULL) = (\"Longitude\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Administradores_Email",
                table: "Administradores",
                column: "Email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Assinaturas_LojaId",
                table: "Assinaturas",
                column: "LojaId",
                unique: true,
                filter: "\"CanceladaEm\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Assinaturas_PlanoId",
                table: "Assinaturas",
                column: "PlanoId");

            migrationBuilder.CreateIndex(
                name: "IX_Categorias_LojaId_Nome",
                table: "Categorias",
                columns: new[] { "LojaId", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Creditos_LojaId_ClienteId",
                table: "Creditos",
                columns: new[] { "LojaId", "ClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_Creditos_LojaId_OcorrenciaId",
                table: "Creditos",
                columns: new[] { "LojaId", "OcorrenciaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Creditos_LojaId_UsadoNaVendaId",
                table: "Creditos",
                columns: new[] { "LojaId", "UsadoNaVendaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Creditos_OcorrenciaId",
                table: "Creditos",
                column: "OcorrenciaId",
                unique: true,
                filter: "\"OcorrenciaId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Mensalidades_AssinaturaId_Competencia",
                table: "Mensalidades",
                columns: new[] { "AssinaturaId", "Competencia" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Mensalidades_Vencimento",
                table: "Mensalidades",
                column: "Vencimento",
                filter: "\"PagaEm\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_ItemVendaId",
                table: "MovimentosEstoque",
                column: "ItemVendaId",
                unique: true,
                filter: "\"ItemVendaId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_ItemVendaId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "ItemVendaId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_OcorrenciaId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "OcorrenciaId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_ProdutoId_Local",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "ProdutoId", "Local" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_UsuarioId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "UsuarioId" });

            migrationBuilder.CreateIndex(
                name: "IX_Ocorrencias_LojaId_ItemVendaId",
                table: "Ocorrencias",
                columns: new[] { "LojaId", "ItemVendaId" });

            migrationBuilder.CreateIndex(
                name: "IX_Ocorrencias_LojaId_ProdutoNovoId",
                table: "Ocorrencias",
                columns: new[] { "LojaId", "ProdutoNovoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Ocorrencias_LojaId_RegistradaPorId",
                table: "Ocorrencias",
                columns: new[] { "LojaId", "RegistradaPorId" });

            migrationBuilder.CreateIndex(
                name: "IX_ParadasRota_LojaId_ClienteId",
                table: "ParadasRota",
                columns: new[] { "LojaId", "ClienteId" });

            migrationBuilder.CreateIndex(
                name: "IX_ParadasRota_LojaId_RotaId",
                table: "ParadasRota",
                columns: new[] { "LojaId", "RotaId" });

            migrationBuilder.CreateIndex(
                name: "IX_ParadasRota_RotaId_ClienteId",
                table: "ParadasRota",
                columns: new[] { "RotaId", "ClienteId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ParadasRota_RotaId_Ordem",
                table: "ParadasRota",
                columns: new[] { "RotaId", "Ordem" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Rotas_LojaId_VendedorId",
                table: "Rotas",
                columns: new[] { "LojaId", "VendedorId" });

            migrationBuilder.CreateIndex(
                name: "IX_Rotas_VendedorId_Data",
                table: "Rotas",
                columns: new[] { "VendedorId", "Data" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Clientes_Usuarios_LojaId_VendedorId",
                table: "Clientes",
                columns: new[] { "LojaId", "VendedorId" },
                principalTable: "Usuarios",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ItensVenda_Produtos_LojaId_ProdutoId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "ProdutoId" },
                principalTable: "Produtos",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ItensVenda_Vendas_LojaId_VendaId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "VendaId" },
                principalTable: "Vendas",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Pagamentos_Parcelas_LojaId_ParcelaId",
                table: "Pagamentos",
                columns: new[] { "LojaId", "ParcelaId" },
                principalTable: "Parcelas",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Pagamentos_Usuarios_LojaId_RecebidoPorId",
                table: "Pagamentos",
                columns: new[] { "LojaId", "RecebidoPorId" },
                principalTable: "Usuarios",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Parcelas_Vendas_LojaId_VendaId",
                table: "Parcelas",
                columns: new[] { "LojaId", "VendaId" },
                principalTable: "Vendas",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Produtos_Categorias_LojaId_CategoriaId",
                table: "Produtos",
                columns: new[] { "LojaId", "CategoriaId" },
                principalTable: "Categorias",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Produtos_Usuarios_LojaId_CadastradoPorId",
                table: "Produtos",
                columns: new[] { "LojaId", "CadastradoPorId" },
                principalTable: "Usuarios",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Vendas_Clientes_LojaId_ClienteId",
                table: "Vendas",
                columns: new[] { "LojaId", "ClienteId" },
                principalTable: "Clientes",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Vendas_Usuarios_LojaId_VendedorId",
                table: "Vendas",
                columns: new[] { "LojaId", "VendedorId" },
                principalTable: "Usuarios",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(Converter);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Clientes_Usuarios_LojaId_VendedorId",
                table: "Clientes");

            migrationBuilder.DropForeignKey(
                name: "FK_ItensVenda_Produtos_LojaId_ProdutoId",
                table: "ItensVenda");

            migrationBuilder.DropForeignKey(
                name: "FK_ItensVenda_Vendas_LojaId_VendaId",
                table: "ItensVenda");

            migrationBuilder.DropForeignKey(
                name: "FK_Pagamentos_Parcelas_LojaId_ParcelaId",
                table: "Pagamentos");

            migrationBuilder.DropForeignKey(
                name: "FK_Pagamentos_Usuarios_LojaId_RecebidoPorId",
                table: "Pagamentos");

            migrationBuilder.DropForeignKey(
                name: "FK_Parcelas_Vendas_LojaId_VendaId",
                table: "Parcelas");

            migrationBuilder.DropForeignKey(
                name: "FK_Produtos_Categorias_LojaId_CategoriaId",
                table: "Produtos");

            migrationBuilder.DropForeignKey(
                name: "FK_Produtos_Usuarios_LojaId_CadastradoPorId",
                table: "Produtos");

            migrationBuilder.DropForeignKey(
                name: "FK_Vendas_Clientes_LojaId_ClienteId",
                table: "Vendas");

            migrationBuilder.DropForeignKey(
                name: "FK_Vendas_Usuarios_LojaId_VendedorId",
                table: "Vendas");

            migrationBuilder.DropTable(
                name: "Administradores");

            migrationBuilder.DropTable(
                name: "Categorias");

            migrationBuilder.DropTable(
                name: "Creditos");

            migrationBuilder.DropTable(
                name: "Mensalidades");

            migrationBuilder.DropTable(
                name: "MovimentosEstoque");

            migrationBuilder.DropTable(
                name: "ParadasRota");

            migrationBuilder.DropTable(
                name: "Assinaturas");

            migrationBuilder.DropTable(
                name: "Ocorrencias");

            migrationBuilder.DropTable(
                name: "Rotas");

            migrationBuilder.DropTable(
                name: "Planos");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Vendas_LojaId_Id",
                table: "Vendas");

            migrationBuilder.DropIndex(
                name: "IX_Vendas_LojaId_ClienteId",
                table: "Vendas");

            migrationBuilder.DropIndex(
                name: "IX_Vendas_LojaId_VendedorId",
                table: "Vendas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Vendas_Entrada",
                table: "Vendas");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Usuarios_LojaId_Id",
                table: "Usuarios");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Usuarios_Expediente",
                table: "Usuarios");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Usuarios_Partida",
                table: "Usuarios");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Produtos_LojaId_Id",
                table: "Produtos");

            migrationBuilder.DropIndex(
                name: "IX_Produtos_LojaId_CadastradoPorId",
                table: "Produtos");

            migrationBuilder.DropIndex(
                name: "IX_Produtos_LojaId_CategoriaId",
                table: "Produtos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Produtos_Preco",
                table: "Produtos");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Parcelas_LojaId_Id",
                table: "Parcelas");

            migrationBuilder.DropIndex(
                name: "IX_Parcelas_LojaId_Vencimento",
                table: "Parcelas");

            migrationBuilder.DropIndex(
                name: "IX_Parcelas_LojaId_VendaId",
                table: "Parcelas");

            migrationBuilder.DropIndex(
                name: "IX_Parcelas_VendaId_Numero",
                table: "Parcelas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Parcelas_Numero",
                table: "Parcelas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Parcelas_Valor",
                table: "Parcelas");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Pagamentos_LojaId_Id",
                table: "Pagamentos");

            migrationBuilder.DropIndex(
                name: "IX_Pagamentos_LojaId_ParcelaId",
                table: "Pagamentos");

            migrationBuilder.DropIndex(
                name: "IX_Pagamentos_LojaId_RecebidoPorId",
                table: "Pagamentos");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Pagamentos_Valor",
                table: "Pagamentos");

            migrationBuilder.DropIndex(
                name: "IX_Lojas_Documento",
                table: "Lojas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Lojas_Juros",
                table: "Lojas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Lojas_MinutosPorVisita",
                table: "Lojas");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Lojas_Multa",
                table: "Lojas");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_ItensVenda_LojaId_Id",
                table: "ItensVenda");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_LojaId_ProdutoId",
                table: "ItensVenda");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_LojaId_VendaId",
                table: "ItensVenda");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_VendaId_ProdutoId",
                table: "ItensVenda");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ItensVenda_Preco",
                table: "ItensVenda");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ItensVenda_Quantidade",
                table: "ItensVenda");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Clientes_LojaId_Id",
                table: "Clientes");

            migrationBuilder.DropIndex(
                name: "IX_Clientes_LojaId_VendedorId",
                table: "Clientes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Clientes_Localizacao",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "AtualizadoEm",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "CriadoEm",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "AtualizadoEm",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "CriadoEm",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "PartidaEndereco",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "AtualizadoEm",
                table: "Produtos");

            migrationBuilder.DropColumn(
                name: "CategoriaId",
                table: "Produtos");

            migrationBuilder.DropColumn(
                name: "CriadoEm",
                table: "Produtos");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Produtos");

            migrationBuilder.DropColumn(
                name: "AtualizadoEm",
                table: "Parcelas");

            migrationBuilder.DropColumn(
                name: "CriadoEm",
                table: "Parcelas");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Parcelas");

            migrationBuilder.DropColumn(
                name: "AtualizadoEm",
                table: "Pagamentos");

            migrationBuilder.DropColumn(
                name: "CriadoEm",
                table: "Pagamentos");

            migrationBuilder.DropColumn(
                name: "FotoReciboUrl",
                table: "Pagamentos");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Pagamentos");

            migrationBuilder.DropColumn(
                name: "Cidade",
                table: "Lojas");

            migrationBuilder.DropColumn(
                name: "CriadaEm",
                table: "Lojas");

            migrationBuilder.DropColumn(
                name: "Documento",
                table: "Lojas");

            migrationBuilder.DropColumn(
                name: "Telefone",
                table: "Lojas");

            migrationBuilder.DropColumn(
                name: "UF",
                table: "Lojas");

            migrationBuilder.DropColumn(
                name: "AtualizadoEm",
                table: "ItensVenda");

            migrationBuilder.DropColumn(
                name: "CriadoEm",
                table: "ItensVenda");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "ItensVenda");

            migrationBuilder.DropColumn(
                name: "AtualizadoEm",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "Bairro",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "Cep",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "Cidade",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "Complemento",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "CriadoEm",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "Logradouro",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "Numero",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "Referencia",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "UF",
                table: "Clientes");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "Clientes");

            migrationBuilder.RenameColumn(
                name: "NomeFantasia",
                table: "Lojas",
                newName: "Nome");

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Vendas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "SenhaHash",
                table: "Usuarios",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "FotoUrl",
                table: "Produtos",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Estoque",
                table: "Produtos",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "QuantidadeAvariada",
                table: "Produtos",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ValorPago",
                table: "Parcelas",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "FotoNotinhaUrl",
                table: "Pagamentos",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "StatusAssinatura",
                table: "Lojas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Endereco",
                table: "Clientes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Vendas_ClienteId",
                table: "Vendas",
                column: "ClienteId");

            migrationBuilder.CreateIndex(
                name: "IX_Vendas_LojaId",
                table: "Vendas",
                column: "LojaId");

            migrationBuilder.CreateIndex(
                name: "IX_Vendas_VendedorId",
                table: "Vendas",
                column: "VendedorId");

            migrationBuilder.CreateIndex(
                name: "IX_Usuarios_LojaId",
                table: "Usuarios",
                column: "LojaId");

            migrationBuilder.CreateIndex(
                name: "IX_Produtos_CadastradoPorId",
                table: "Produtos",
                column: "CadastradoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_Produtos_LojaId",
                table: "Produtos",
                column: "LojaId");

            migrationBuilder.CreateIndex(
                name: "IX_Parcelas_LojaId",
                table: "Parcelas",
                column: "LojaId");

            migrationBuilder.CreateIndex(
                name: "IX_Parcelas_Vencimento",
                table: "Parcelas",
                column: "Vencimento");

            migrationBuilder.CreateIndex(
                name: "IX_Parcelas_VendaId",
                table: "Parcelas",
                column: "VendaId");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamentos_LojaId",
                table: "Pagamentos",
                column: "LojaId");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamentos_ParcelaId",
                table: "Pagamentos",
                column: "ParcelaId");

            migrationBuilder.CreateIndex(
                name: "IX_Pagamentos_RecebidoPorId",
                table: "Pagamentos",
                column: "RecebidoPorId");

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_LojaId",
                table: "ItensVenda",
                column: "LojaId");

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_ProdutoId",
                table: "ItensVenda",
                column: "ProdutoId");

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_VendaId",
                table: "ItensVenda",
                column: "VendaId");

            migrationBuilder.CreateIndex(
                name: "IX_Clientes_LojaId",
                table: "Clientes",
                column: "LojaId");

            migrationBuilder.CreateIndex(
                name: "IX_Clientes_VendedorId",
                table: "Clientes",
                column: "VendedorId");

            migrationBuilder.AddForeignKey(
                name: "FK_Clientes_Usuarios_VendedorId",
                table: "Clientes",
                column: "VendedorId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ItensVenda_Produtos_ProdutoId",
                table: "ItensVenda",
                column: "ProdutoId",
                principalTable: "Produtos",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_ItensVenda_Vendas_VendaId",
                table: "ItensVenda",
                column: "VendaId",
                principalTable: "Vendas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Pagamentos_Parcelas_ParcelaId",
                table: "Pagamentos",
                column: "ParcelaId",
                principalTable: "Parcelas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Pagamentos_Usuarios_RecebidoPorId",
                table: "Pagamentos",
                column: "RecebidoPorId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Parcelas_Vendas_VendaId",
                table: "Parcelas",
                column: "VendaId",
                principalTable: "Vendas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Produtos_Usuarios_CadastradoPorId",
                table: "Produtos",
                column: "CadastradoPorId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Vendas_Clientes_ClienteId",
                table: "Vendas",
                column: "ClienteId",
                principalTable: "Clientes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Vendas_Usuarios_VendedorId",
                table: "Vendas",
                column: "VendedorId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
