using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cobranca.Infrastructure.Dados.Migrations
{
    /// <inheritdoc />
    public partial class VariacoesDeProduto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ItensVenda_Produtos_LojaId_ProdutoId",
                table: "ItensVenda");

            migrationBuilder.DropForeignKey(
                name: "FK_MovimentosEstoque_Produtos_LojaId_ProdutoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropForeignKey(
                name: "FK_Ocorrencias_Produtos_LojaId_ProdutoNovoId",
                table: "Ocorrencias");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ocorrencias_ProdutoNovo",
                table: "Ocorrencias");

            migrationBuilder.RenameColumn(
                name: "ProdutoNovoId",
                table: "Ocorrencias",
                newName: "VariacaoNovaId");

            migrationBuilder.RenameIndex(
                name: "IX_Ocorrencias_LojaId_ProdutoNovoId",
                table: "Ocorrencias",
                newName: "IX_Ocorrencias_LojaId_VariacaoNovaId");

            migrationBuilder.RenameColumn(
                name: "ProdutoId",
                table: "MovimentosEstoque",
                newName: "VariacaoId");

            migrationBuilder.RenameIndex(
                name: "IX_MovimentosEstoque_LojaId_ProdutoId",
                table: "MovimentosEstoque",
                newName: "IX_MovimentosEstoque_LojaId_VariacaoId");

            migrationBuilder.RenameIndex(
                name: "IX_MovimentosEstoque_LojaId_LocalId_ProdutoId",
                table: "MovimentosEstoque",
                newName: "IX_MovimentosEstoque_LojaId_LocalId_VariacaoId");

            migrationBuilder.RenameColumn(
                name: "ProdutoId",
                table: "ItensVenda",
                newName: "VariacaoId");

            migrationBuilder.RenameIndex(
                name: "IX_ItensVenda_VendaId_ProdutoId",
                table: "ItensVenda",
                newName: "IX_ItensVenda_VendaId_VariacaoId");

            migrationBuilder.RenameIndex(
                name: "IX_ItensVenda_LojaId_ProdutoId",
                table: "ItensVenda",
                newName: "IX_ItensVenda_LojaId_VariacaoId");

            migrationBuilder.CreateTable(
                name: "Variacoes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProdutoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Cor = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Tamanho = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    Codigo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    PrecoProprio = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    FotoUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Ativo = table.Column<bool>(type: "boolean", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    LojaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Variacoes", x => x.Id);
                    table.UniqueConstraint("AK_Variacoes_LojaId_Id", x => new { x.LojaId, x.Id });
                    table.CheckConstraint("CK_Variacoes_Preco", "\"PrecoProprio\" IS NULL OR \"PrecoProprio\" > 0");
                    table.ForeignKey(
                        name: "FK_Variacoes_Lojas_LojaId",
                        column: x => x.LojaId,
                        principalTable: "Lojas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Variacoes_Produtos_LojaId_ProdutoId",
                        columns: x => new { x.LojaId, x.ProdutoId },
                        principalTable: "Produtos",
                        principalColumns: new[] { "LojaId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            // Cada produto que já existe ganha a variação padrão (sem cor nem tamanho) com o MESMO Id do produto.
            // Assim o que já estava gravado em MovimentosEstoque, ItensVenda e Ocorrencias (o Id do produto,
            // agora na coluna renomeada para VariacaoId) passa a apontar para a variação certa, sem perder estoque nem vendas.
            migrationBuilder.Sql("""
                INSERT INTO "Variacoes" ("Id", "ProdutoId", "LojaId", "Ativo", "CriadoEm", "AtualizadoEm")
                SELECT "Id", "Id", "LojaId", TRUE, "CriadoEm", "AtualizadoEm" FROM "Produtos";
                """);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ocorrencias_VariacaoNova",
                table: "Ocorrencias",
                sql: "(\"VariacaoNovaId\" IS NOT NULL) = (\"Tipo\" = 'TrocaOutroProduto')");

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

            migrationBuilder.AddForeignKey(
                name: "FK_ItensVenda_Variacoes_LojaId_VariacaoId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "VariacaoId" },
                principalTable: "Variacoes",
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ItensVenda_Variacoes_LojaId_VariacaoId",
                table: "ItensVenda");

            migrationBuilder.DropForeignKey(
                name: "FK_MovimentosEstoque_Variacoes_LojaId_VariacaoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropForeignKey(
                name: "FK_Ocorrencias_Variacoes_LojaId_VariacaoNovaId",
                table: "Ocorrencias");

            // Volta a apontar para o produto. Atenção: se uma venda tiver duas cores do mesmo produto,
            // a volta falha no índice único (VendaId, ProdutoId) — nesse caso não dá para desfazer sem perder informação.
            migrationBuilder.Sql("""
                UPDATE "MovimentosEstoque" m SET "VariacaoId" = v."ProdutoId" FROM "Variacoes" v WHERE m."VariacaoId" = v."Id";
                UPDATE "ItensVenda" i SET "VariacaoId" = v."ProdutoId" FROM "Variacoes" v WHERE i."VariacaoId" = v."Id";
                UPDATE "Ocorrencias" o SET "VariacaoNovaId" = v."ProdutoId" FROM "Variacoes" v WHERE o."VariacaoNovaId" = v."Id";
                """);

            migrationBuilder.DropTable(
                name: "Variacoes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ocorrencias_VariacaoNova",
                table: "Ocorrencias");

            migrationBuilder.RenameColumn(
                name: "VariacaoNovaId",
                table: "Ocorrencias",
                newName: "ProdutoNovoId");

            migrationBuilder.RenameIndex(
                name: "IX_Ocorrencias_LojaId_VariacaoNovaId",
                table: "Ocorrencias",
                newName: "IX_Ocorrencias_LojaId_ProdutoNovoId");

            migrationBuilder.RenameColumn(
                name: "VariacaoId",
                table: "MovimentosEstoque",
                newName: "ProdutoId");

            migrationBuilder.RenameIndex(
                name: "IX_MovimentosEstoque_LojaId_VariacaoId",
                table: "MovimentosEstoque",
                newName: "IX_MovimentosEstoque_LojaId_ProdutoId");

            migrationBuilder.RenameIndex(
                name: "IX_MovimentosEstoque_LojaId_LocalId_VariacaoId",
                table: "MovimentosEstoque",
                newName: "IX_MovimentosEstoque_LojaId_LocalId_ProdutoId");

            migrationBuilder.RenameColumn(
                name: "VariacaoId",
                table: "ItensVenda",
                newName: "ProdutoId");

            migrationBuilder.RenameIndex(
                name: "IX_ItensVenda_VendaId_VariacaoId",
                table: "ItensVenda",
                newName: "IX_ItensVenda_VendaId_ProdutoId");

            migrationBuilder.RenameIndex(
                name: "IX_ItensVenda_LojaId_VariacaoId",
                table: "ItensVenda",
                newName: "IX_ItensVenda_LojaId_ProdutoId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ocorrencias_ProdutoNovo",
                table: "Ocorrencias",
                sql: "(\"ProdutoNovoId\" IS NOT NULL) = (\"Tipo\" = 'TrocaOutroProduto')");

            migrationBuilder.AddForeignKey(
                name: "FK_ItensVenda_Produtos_LojaId_ProdutoId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "ProdutoId" },
                principalTable: "Produtos",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MovimentosEstoque_Produtos_LojaId_ProdutoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "ProdutoId" },
                principalTable: "Produtos",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Ocorrencias_Produtos_LojaId_ProdutoNovoId",
                table: "Ocorrencias",
                columns: new[] { "LojaId", "ProdutoNovoId" },
                principalTable: "Produtos",
                principalColumns: new[] { "LojaId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }
    }
}
