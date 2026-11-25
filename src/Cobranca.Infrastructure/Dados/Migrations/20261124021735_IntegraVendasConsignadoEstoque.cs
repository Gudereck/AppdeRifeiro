using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cobranca.Infrastructure.Dados.Migrations
{
    /// <inheritdoc />
    public partial class IntegraVendasConsignadoEstoque : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ItensVenda_Variacoes_LojaId_ProdutoId_VariacaoId",
                table: "ItensVenda");

            migrationBuilder.DropForeignKey(
                name: "FK_MovimentosEstoque_Variacoes_LojaId_ProdutoId_VariacaoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropForeignKey(
                name: "FK_Ocorrencias_Variacoes_LojaId_ProdutoNovoId_VariacaoNovaId",
                table: "Ocorrencias");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_Variacoes_LojaId_ProdutoId_Id",
                table: "Variacoes");

            migrationBuilder.DropIndex(
                name: "IX_Variacoes_ProdutoId_Cor_Tamanho_Voltagem",
                table: "Variacoes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Variacoes_Preco",
                table: "Variacoes");

            migrationBuilder.DropIndex(
                name: "IX_Ocorrencias_LojaId_ProdutoNovoId_VariacaoNovaId",
                table: "Ocorrencias");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ocorrencias_ProdutoEVariacao",
                table: "Ocorrencias");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ocorrencias_ProdutoNovo",
                table: "Ocorrencias");

            migrationBuilder.DropIndex(
                name: "IX_MovimentosEstoque_LojaId_ProdutoId_Local",
                table: "MovimentosEstoque");

            migrationBuilder.DropIndex(
                name: "IX_MovimentosEstoque_LojaId_VariacaoId_Local",
                table: "MovimentosEstoque");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_LojaId_ProdutoId_VariacaoId",
                table: "ItensVenda");


            migrationBuilder.DropColumn(
                name: "ProdutoNovoId",
                table: "Ocorrencias");


            migrationBuilder.DropColumn(
                name: "ProdutoId",
                table: "ItensVenda");

            // A frequência fica nas datas das parcelas; a modalidade é nova (toda venda antiga é crediário).
            migrationBuilder.DropColumn(
                name: "Frequencia",
                table: "Vendas");

            migrationBuilder.AddColumn<string>(
                name: "Modalidade",
                table: "Vendas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Crediario");

            migrationBuilder.AddColumn<Guid>(
                name: "LocalId",
                table: "MovimentosEstoque",
                type: "uuid",
                nullable: true);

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

            migrationBuilder.AlterColumn<string>(
                name: "Tamanho",
                table: "Variacoes",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldDefaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "Cor",
                table: "Variacoes",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(40)",
                oldMaxLength: 40,
                oldDefaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Codigo",
                table: "Variacoes",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FotoUrl",
                table: "Variacoes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PrecoProprio",
                table: "Variacoes",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChavePix",
                table: "Usuarios",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Preco",
                table: "Produtos",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // Preço base do produto = o menor preço das variações; a variação que custa diferente guarda o preço próprio.
            // Cor/tamanho vazios viram nulos (padrão), e a voltagem passa a fazer parte do tamanho ("Casal · 220V").
            migrationBuilder.Sql("""
                UPDATE "Produtos" p SET "Preco" = COALESCE((SELECT MIN(v."Preco") FROM "Variacoes" v WHERE v."ProdutoId" = p."Id"), 0.01);
                UPDATE "Variacoes" v SET "PrecoProprio" = CASE WHEN v."Preco" <> p."Preco" THEN v."Preco" END
                    FROM "Produtos" p WHERE p."Id" = v."ProdutoId";
                UPDATE "Variacoes" SET
                    "Cor" = NULLIF(btrim("Cor"), ''),
                    "Tamanho" = NULLIF(concat_ws(' · ', NULLIF(btrim("Tamanho"), ''), NULLIF(btrim("Voltagem"), '')), '');
                """);

            migrationBuilder.DropColumn(
                name: "Preco",
                table: "Variacoes");

            migrationBuilder.DropColumn(
                name: "Voltagem",
                table: "Variacoes");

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
                defaultValue: "Dinheiro");

            migrationBuilder.AddColumn<Guid>(
                name: "AcertoId",
                table: "MovimentosEstoque",
                type: "uuid",
                nullable: true);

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

            migrationBuilder.Sql("""
                INSERT INTO "LocaisEstoque" ("Id", "LojaId", "Nome", "Tipo", "ResponsavelId", "CriadoEm", "AtualizadoEm", "Ativo")
                SELECT gen_random_uuid(), l."Id", 'Depósito', 'Deposito', NULL, now(), now(), true FROM "Lojas" l;
                INSERT INTO "LocaisEstoque" ("Id", "LojaId", "Nome", "Tipo", "ResponsavelId", "CriadoEm", "AtualizadoEm", "Ativo")
                SELECT gen_random_uuid(), l."Id", 'Avariados', 'Avariados', NULL, now(), now(), true FROM "Lojas" l;
                INSERT INTO "LocaisEstoque" ("Id", "LojaId", "Nome", "Tipo", "ResponsavelId", "CriadoEm", "AtualizadoEm", "Ativo")
                SELECT gen_random_uuid(), u."LojaId", 'Estoque de ' || u."Nome", 'Vendedor', u."Id", now(), now(), true
                FROM "Usuarios" u WHERE u."Perfil" = 'Vendedor';
                UPDATE "MovimentosEstoque" m SET "LocalId" = le."Id"
                    FROM "LocaisEstoque" le
                    WHERE le."LojaId" = m."LojaId"
                      AND le."Tipo" = CASE m."Local" WHEN 'Avariado' THEN 'Avariados' ELSE 'Deposito' END;
                """);

            migrationBuilder.AlterColumn<Guid>(
                name: "LocalId",
                table: "MovimentosEstoque",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.DropColumn(
                name: "Local",
                table: "MovimentosEstoque");

            migrationBuilder.DropIndex(
                name: "IX_MovimentosEstoque_LojaId_ProdutoId_VariacaoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropColumn(
                name: "ProdutoId",
                table: "MovimentosEstoque");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_LocalId_VariacaoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "LocalId", "VariacaoId" });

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
                name: "IX_Variacoes_LojaId_Codigo",
                table: "Variacoes",
                columns: new[] { "LojaId", "Codigo" },
                unique: true,
                filter: "\"Codigo\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Variacoes_LojaId_ProdutoId",
                table: "Variacoes",
                columns: new[] { "LojaId", "ProdutoId" });

            migrationBuilder.CreateIndex(
                name: "IX_Variacoes_ProdutoId_Cor_Tamanho",
                table: "Variacoes",
                columns: new[] { "ProdutoId", "Cor", "Tamanho" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Variacoes_Preco",
                table: "Variacoes",
                sql: "\"PrecoProprio\" IS NULL OR \"PrecoProprio\" > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Produtos_Preco",
                table: "Produtos",
                sql: "\"Preco\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Parcelas_LojaId_PerdaRegistradaPorId",
                table: "Parcelas",
                columns: new[] { "LojaId", "PerdaRegistradaPorId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Parcelas_Perda",
                table: "Parcelas",
                sql: "(\"PerdaRegistradaEm\" IS NULL) = (\"PerdaRegistradaPorId\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_Ocorrencias_LojaId_VariacaoNovaId",
                table: "Ocorrencias",
                columns: new[] { "LojaId", "VariacaoNovaId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ocorrencias_VariacaoNova",
                table: "Ocorrencias",
                sql: "(\"VariacaoNovaId\" IS NOT NULL) = (\"Tipo\" = 'TrocaOutroProduto')");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_AcertoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "AcertoId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_TransferenciaId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "TransferenciaId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_VariacaoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "VariacaoId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_MovimentosEstoque_UmaOrigem",
                table: "MovimentosEstoque",
                sql: "num_nonnulls(\"ItemVendaId\", \"AcertoId\", \"OcorrenciaId\", \"TransferenciaId\") <= 1");

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_LojaId_VariacaoId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "VariacaoId" });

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
                name: "FK_ItensVenda_Variacoes_LojaId_VariacaoId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "VariacaoId" },
                principalTable: "Variacoes",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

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
                name: "FK_MovimentosEstoque_Variacoes_LojaId_VariacaoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "VariacaoId" },
                principalTable: "Variacoes",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Ocorrencias_Variacoes_LojaId_VariacaoNovaId",
                table: "Ocorrencias",
                columns: new[] { "LojaId", "VariacaoNovaId" },
                principalTable: "Variacoes",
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
            throw new NotSupportedException(
                "Esta migration converte dados (locais de estoque, preços e variações) e não tem volta automática. " +
                "Para voltar, restaure o backup feito antes de atualizar (ver docs/deploy.md).");
        }
    }
}