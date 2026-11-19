namespace Cobranca.Infrastructure.Dados.Migrations
{
    /// <summary>
    /// Conversão dos dados que já existiam no modelo anterior (migration Inicial).
    /// Sem isto a migration apagava estoque, endereços, valores pagos, fotos de recibo e a situação
    /// das lojas, e falhava com mais de uma loja (Documento único preenchido com '' em todas).
    ///
    /// Ordem: <see cref="Guardar"/> roda antes de qualquer coluna ser apagada (copia os dados para
    /// tabelas temporárias, que somem no fim da transação); <see cref="Converter"/> roda no fim,
    /// com as tabelas novas já criadas. Num banco vazio as duas não fazem nada.
    /// </summary>
    public partial class ModelagemNormalizada
    {
        private const string Guardar = """
            -- Problemas que não dá para corrigir sozinho: para com uma mensagem clara.
            DO $$
            BEGIN
                IF EXISTS (SELECT 1 FROM "ItensVenda" GROUP BY "VendaId", "ProdutoId" HAVING count(*) > 1) THEN
                    RAISE EXCEPTION 'Há vendas com o mesmo produto em dois itens. Junte os itens antes de migrar.';
                END IF;
                IF EXISTS (SELECT 1 FROM "Parcelas" GROUP BY "VendaId", "Numero" HAVING count(*) > 1)
                   OR EXISTS (SELECT 1 FROM "Parcelas" WHERE "Numero" NOT BETWEEN 1 AND 12 OR "Valor" <= 0) THEN
                    RAISE EXCEPTION 'Há parcelas com número repetido, fora de 1 a 12 ou com valor <= 0.';
                END IF;
                IF EXISTS (SELECT 1 FROM "Produtos" WHERE "Preco" <= 0)
                   OR EXISTS (SELECT 1 FROM "ItensVenda" WHERE "Quantidade" <= 0 OR "PrecoUnitario" <= 0)
                   OR EXISTS (SELECT 1 FROM "Vendas" WHERE "Entrada" < 0)
                   OR EXISTS (SELECT 1 FROM "Pagamentos" WHERE "Valor" <= 0) THEN
                    RAISE EXCEPTION 'Há preço, quantidade, entrada ou pagamento inválido (zero ou negativo).';
                END IF;
            END $$;

            -- Localização pela metade não serve para a rota: limpa as duas.
            UPDATE "Clientes" SET "Latitude" = NULL, "Longitude" = NULL
             WHERE ("Latitude" IS NULL) <> ("Longitude" IS NULL);
            UPDATE "Usuarios" SET "PartidaLatitude" = NULL, "PartidaLongitude" = NULL
             WHERE ("PartidaLatitude" IS NULL) <> ("PartidaLongitude" IS NULL);

            CREATE TEMP TABLE _lojas ON COMMIT DROP AS SELECT "Id", "StatusAssinatura" FROM "Lojas";
            CREATE TEMP TABLE _produtos ON COMMIT DROP AS
                SELECT "Id", "LojaId", "CadastradoPorId", "Estoque", "QuantidadeAvariada" FROM "Produtos";
            CREATE TEMP TABLE _clientes ON COMMIT DROP AS SELECT "Id", "Endereco" FROM "Clientes";
            CREATE TEMP TABLE _parcelas ON COMMIT DROP AS SELECT "Id", "ValorPago" FROM "Parcelas";
            CREATE TEMP TABLE _pagamentos ON COMMIT DROP AS
                SELECT "Id", "FotoNotinhaUrl" FROM "Pagamentos" WHERE "FotoNotinhaUrl" IS NOT NULL;
            CREATE TEMP TABLE _vendas ON COMMIT DROP AS SELECT "Id" FROM "Vendas" WHERE "Status" = 'Devolvida';
            """;

        private const string Converter = """
            -- Datas de sincronização: os registros antigos entram como criados agora.
            UPDATE "Lojas"      SET "CriadaEm" = now() WHERE "CriadaEm" = '-infinity' OR "CriadaEm" < '0002-01-01';
            UPDATE "Usuarios"   SET "CriadoEm" = now(), "AtualizadoEm" = now() WHERE "CriadoEm" < '0002-01-01';
            UPDATE "Clientes"   SET "CriadoEm" = now(), "AtualizadoEm" = now() WHERE "CriadoEm" < '0002-01-01';
            UPDATE "Produtos"   SET "CriadoEm" = now(), "AtualizadoEm" = now() WHERE "CriadoEm" < '0002-01-01';
            UPDATE "Vendas"     SET "CriadoEm" = "CriadaEm", "AtualizadoEm" = now() WHERE "CriadoEm" < '0002-01-01';
            UPDATE "ItensVenda" SET "CriadoEm" = now(), "AtualizadoEm" = now() WHERE "CriadoEm" < '0002-01-01';
            UPDATE "Parcelas"   SET "CriadoEm" = now(), "AtualizadoEm" = now() WHERE "CriadoEm" < '0002-01-01';
            UPDATE "Pagamentos" SET "CriadoEm" = "RecebidoEm", "AtualizadoEm" = now() WHERE "CriadoEm" < '0002-01-01';

            -- Endereço em texto único: vai inteiro para o logradouro; o resto o dono completa depois.
            UPDATE "Clientes" c
               SET "Logradouro" = left(o."Endereco", 200),
                   "Numero"     = 'S/N',
                   "Referencia" = CASE WHEN length(o."Endereco") > 200 THEN left(o."Endereco", 300) END
              FROM _clientes o
             WHERE o."Id" = c."Id";

            -- A foto do recibo só mudou de nome.
            UPDATE "Pagamentos" p SET "FotoReciboUrl" = left(o."FotoNotinhaUrl", 500)
              FROM _pagamentos o WHERE o."Id" = p."Id";

            -- Valor pago sem pagamento correspondente: vira um pagamento, para o saldo não mudar.
            INSERT INTO "Pagamentos" ("Id", "LojaId", "ParcelaId", "Valor", "RecebidoEm", "RecebidoPorId",
                                      "CriadoEm", "AtualizadoEm")
            SELECT gen_random_uuid(), pa."LojaId", pa."Id", o."ValorPago" - coalesce(pg.soma, 0), now(), v."VendedorId",
                   now(), now()
              FROM _parcelas o
              JOIN "Parcelas" pa ON pa."Id" = o."Id"
              JOIN "Vendas" v ON v."Id" = pa."VendaId"
              LEFT JOIN (SELECT "ParcelaId", sum("Valor") AS soma FROM "Pagamentos" GROUP BY "ParcelaId") pg
                     ON pg."ParcelaId" = pa."Id"
             WHERE o."ValorPago" > coalesce(pg.soma, 0);

            -- Estoque e avariados viram um ajuste inicial (o histórico anterior não existia).
            INSERT INTO "MovimentosEstoque" ("Id", "LojaId", "ProdutoId", "Tipo", "Local", "Quantidade", "UsuarioId",
                                             "CriadoEm", "AtualizadoEm")
            SELECT gen_random_uuid(), "LojaId", "Id", 'Ajuste', 'Disponivel', "Estoque", "CadastradoPorId", now(), now()
              FROM _produtos WHERE "Estoque" <> 0
            UNION ALL
            SELECT gen_random_uuid(), "LojaId", "Id", 'Ajuste', 'Avariado', "QuantidadeAvariada", "CadastradoPorId", now(), now()
              FROM _produtos WHERE "QuantidadeAvariada" <> 0;

            -- Venda marcada como devolvida: cada item ganha uma devolução, que é de onde a situação passa a ser calculada.
            INSERT INTO "Ocorrencias" ("Id", "LojaId", "ItemVendaId", "Tipo", "Quantidade", "ComDefeito", "Motivo",
                                       "Acerto", "Valor", "RegistradaEm", "RegistradaPorId", "CriadoEm", "AtualizadoEm")
            SELECT gen_random_uuid(), i."LojaId", i."Id", 'Devolucao', i."Quantidade", false,
                   'Venda devolvida (registrada antes da migração)', 'Nenhum', 0, now(), v."VendedorId", now(), now()
              FROM _vendas o
              JOIN "Vendas" v ON v."Id" = o."Id"
              JOIN "ItensVenda" i ON i."VendaId" = v."Id";

            -- Situação da assinatura: cada loja ganha uma assinatura que reproduz a situação que tinha.
            -- O plano é provisório (valor 0): o administrador escolhe o plano certo depois.
            DO $$
            DECLARE
                plano uuid := gen_random_uuid();
                mes_passado date := date_trunc('month', current_date - interval '1 month')::date;
            BEGIN
                IF NOT EXISTS (SELECT 1 FROM _lojas) THEN RETURN; END IF;

                INSERT INTO "Planos" ("Id", "Nome", "ValorMensal", "Ativo") VALUES (plano, 'Migrado (definir plano)', 0, false);

                INSERT INTO "Assinaturas" ("Id", "LojaId", "PlanoId", "Inicio", "FimTeste", "DiaVencimento", "CanceladaEm")
                SELECT gen_random_uuid(), "Id", plano,
                       CASE "StatusAssinatura"
                           WHEN 'EmTeste'  THEN current_date
                           WHEN 'Atrasada' THEN mes_passado
                           ELSE current_date - 1 END,
                       CASE "StatusAssinatura"
                           WHEN 'EmTeste'  THEN current_date + 30
                           WHEN 'Atrasada' THEN mes_passado
                           ELSE current_date - 1 END,
                       10,
                       CASE WHEN "StatusAssinatura" = 'Cancelada' THEN now() END
                  FROM _lojas;

                -- Atrasada = tem mensalidade vencida e não paga.
                INSERT INTO "Mensalidades" ("Id", "AssinaturaId", "Competencia", "Vencimento", "Valor")
                SELECT gen_random_uuid(), a."Id", mes_passado, mes_passado + 9, 0
                  FROM "Assinaturas" a JOIN _lojas l ON l."Id" = a."LojaId"
                 WHERE l."StatusAssinatura" = 'Atrasada';
            END $$;
            """;
    }
}
