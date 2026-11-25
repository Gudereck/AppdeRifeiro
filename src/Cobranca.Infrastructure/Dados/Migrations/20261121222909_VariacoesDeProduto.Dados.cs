namespace Cobranca.Infrastructure.Dados.Migrations
{
    public partial class VariacoesDeProduto
    {
        private const string ConverterParaVariacoes = """
            INSERT INTO "Variacoes" ("Id", "LojaId", "ProdutoId", "Cor", "Tamanho", "Voltagem", "Preco", "Ativo", "CriadoEm", "AtualizadoEm")
            SELECT gen_random_uuid(), p."LojaId", p."Id", '', '', '', p."Preco", true, p."CriadoEm", now()
              FROM "Produtos" p;

            UPDATE "MovimentosEstoque" m SET "VariacaoId" = v."Id" FROM "Variacoes" v WHERE v."ProdutoId" = m."ProdutoId";
            UPDATE "ItensVenda" i SET "VariacaoId" = v."Id" FROM "Variacoes" v WHERE v."ProdutoId" = i."ProdutoId";
            UPDATE "Ocorrencias" o SET "VariacaoNovaId" = v."Id" FROM "Variacoes" v WHERE v."ProdutoId" = o."ProdutoNovoId";
            """;
    }
}
