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
                name: "CK_Produtos_Preco",
                table: "Produtos");

            migrationBuilder.DropIndex(
                name: "IX_Ocorrencias_LojaId_ProdutoNovoId",
                table: "Ocorrencias");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Ocorrencias_ProdutoNovo",
                table: "Ocorrencias");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_LojaId_ProdutoId",
                table: "ItensVenda");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_VendaId_ProdutoId",
                table: "ItensVenda");

            migrationBuilder.AddColumn<Guid>(
                name: "VariacaoNovaId",
                table: "Ocorrencias",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VariacaoId",
                table: "MovimentosEstoque",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "VariacaoId",
                table: "ItensVenda",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.CreateTable(
                name: "Variacoes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProdutoId = table.Column<Guid>(type: "uuid", nullable: false),
                    Cor = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValue: ""),
                    Tamanho = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValue: ""),
                    Voltagem = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, defaultValue: ""),
                    Preco = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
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
                    table.UniqueConstraint("AK_Variacoes_LojaId_ProdutoId_Id", x => new { x.LojaId, x.ProdutoId, x.Id });
                    table.CheckConstraint("CK_Variacoes_Preco", "\"Preco\" > 0");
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

            // Cada produto que já existe vira uma variação padrão com o preço dele; estoque, vendas e trocas
            // passam a apontar para ela. Só depois o preço sai da tabela de produtos.
            migrationBuilder.Sql(ConverterParaVariacoes);

            migrationBuilder.DropColumn(
                name: "Preco",
                table: "Produtos");

            migrationBuilder.CreateIndex(
                name: "IX_Ocorrencias_LojaId_ProdutoNovoId_VariacaoNovaId",
                table: "Ocorrencias",
                columns: new[] { "LojaId", "ProdutoNovoId", "VariacaoNovaId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ocorrencias_ProdutoEVariacao",
                table: "Ocorrencias",
                sql: "(\"ProdutoNovoId\" IS NULL) = (\"VariacaoNovaId\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ocorrencias_ProdutoNovo",
                table: "Ocorrencias",
                sql: "(\"VariacaoNovaId\" IS NOT NULL) = (\"Tipo\" = 'TrocaOutroProduto')");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_ProdutoId_VariacaoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "ProdutoId", "VariacaoId" });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_LojaId_VariacaoId_Local",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "VariacaoId", "Local" });

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_LojaId_ProdutoId_VariacaoId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "ProdutoId", "VariacaoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_VendaId_VariacaoId",
                table: "ItensVenda",
                columns: new[] { "VendaId", "VariacaoId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Variacoes_ProdutoId_Cor_Tamanho_Voltagem",
                table: "Variacoes",
                columns: new[] { "ProdutoId", "Cor", "Tamanho", "Voltagem" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_ItensVenda_Variacoes_LojaId_ProdutoId_VariacaoId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "ProdutoId", "VariacaoId" },
                principalTable: "Variacoes",
                principalColumns: new[] { "LojaId", "ProdutoId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MovimentosEstoque_Variacoes_LojaId_ProdutoId_VariacaoId",
                table: "MovimentosEstoque",
                columns: new[] { "LojaId", "ProdutoId", "VariacaoId" },
                principalTable: "Variacoes",
                principalColumns: new[] { "LojaId", "ProdutoId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Ocorrencias_Variacoes_LojaId_ProdutoNovoId_VariacaoNovaId",
                table: "Ocorrencias",
                columns: new[] { "LojaId", "ProdutoNovoId", "VariacaoNovaId" },
                principalTable: "Variacoes",
                principalColumns: new[] { "LojaId", "ProdutoId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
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

            migrationBuilder.AddColumn<decimal>(
                name: "Preco",
                table: "Produtos",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // O preço volta para o produto (o menor entre as variações) antes de as variações sumirem.
            // Se uma venda tiver duas variações do mesmo produto, a volta para a versão anterior falha
            // de propósito no índice único: o modelo antigo não tem como guardar isso.
            migrationBuilder.Sql("""
                UPDATE "Produtos" p SET "Preco" = (SELECT min(v."Preco") FROM "Variacoes" v WHERE v."ProdutoId" = p."Id");
                """);

            migrationBuilder.DropTable(
                name: "Variacoes");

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
                name: "IX_MovimentosEstoque_LojaId_ProdutoId_VariacaoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropIndex(
                name: "IX_MovimentosEstoque_LojaId_VariacaoId_Local",
                table: "MovimentosEstoque");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_LojaId_ProdutoId_VariacaoId",
                table: "ItensVenda");

            migrationBuilder.DropIndex(
                name: "IX_ItensVenda_VendaId_VariacaoId",
                table: "ItensVenda");

            migrationBuilder.DropColumn(
                name: "VariacaoNovaId",
                table: "Ocorrencias");

            migrationBuilder.DropColumn(
                name: "VariacaoId",
                table: "MovimentosEstoque");

            migrationBuilder.DropColumn(
                name: "VariacaoId",
                table: "ItensVenda");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Produtos_Preco",
                table: "Produtos",
                sql: "\"Preco\" > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Ocorrencias_LojaId_ProdutoNovoId",
                table: "Ocorrencias",
                columns: new[] { "LojaId", "ProdutoNovoId" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Ocorrencias_ProdutoNovo",
                table: "Ocorrencias",
                sql: "(\"ProdutoNovoId\" IS NOT NULL) = (\"Tipo\" = 'TrocaOutroProduto')");

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_LojaId_ProdutoId",
                table: "ItensVenda",
                columns: new[] { "LojaId", "ProdutoId" });

            migrationBuilder.CreateIndex(
                name: "IX_ItensVenda_VendaId_ProdutoId",
                table: "ItensVenda",
                columns: new[] { "VendaId", "ProdutoId" },
                unique: true);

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
