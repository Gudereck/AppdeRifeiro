using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Domain.Servicos;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Cobranca.Api.Tests;

/// <summary>
/// A migration ModelagemNormalizada em um banco que já tinha dados do modelo antigo:
/// nada pode se perder (estoque, endereço, valor pago, foto do recibo, situação da loja).
/// </summary>
public class MigracaoTests
{
    private static readonly Guid LojaA = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid LojaB = Guid.Parse("00000000-0000-0000-0000-00000000000b");

    private const string DadosAntigos = """
        INSERT INTO "Lojas" VALUES
          ('00000000-0000-0000-0000-00000000000a', 'Loja A', 'Atrasada', false, 0, 0, 10),
          ('00000000-0000-0000-0000-00000000000b', 'Loja B', 'EmTeste',  false, 0, 0, 10);
        INSERT INTO "Usuarios" VALUES ('00000000-0000-0000-0000-0000000000a1', 'Dono', 'dono@a', 'h', 'Dono', true,
          -23.5, NULL, '08:00', '18:00', '00000000-0000-0000-0000-00000000000a');
        INSERT INTO "Clientes" VALUES ('00000000-0000-0000-0000-0000000000c1', 'Maria', '119', 'Rua X, 10 - Centro', NULL, NULL,
          '00000000-0000-0000-0000-0000000000a1', '00000000-0000-0000-0000-00000000000a');
        INSERT INTO "Produtos" VALUES ('00000000-0000-0000-0000-0000000000b1', 'Panela', 100, NULL, 7, 1,
          '00000000-0000-0000-0000-0000000000a1', true, '00000000-0000-0000-0000-00000000000a');
        INSERT INTO "Vendas" VALUES
          ('00000000-0000-0000-0000-0000000000d1', '00000000-0000-0000-0000-0000000000c1', '00000000-0000-0000-0000-0000000000a1', now(), 0, 'Mensal', 'Ativa', '00000000-0000-0000-0000-00000000000a'),
          ('00000000-0000-0000-0000-0000000000d2', '00000000-0000-0000-0000-0000000000c1', '00000000-0000-0000-0000-0000000000a1', now(), 0, 'Mensal', 'Devolvida', '00000000-0000-0000-0000-00000000000a');
        INSERT INTO "ItensVenda" VALUES
          ('00000000-0000-0000-0000-0000000000e1', '00000000-0000-0000-0000-0000000000d1', '00000000-0000-0000-0000-0000000000b1', 1, 100, '00000000-0000-0000-0000-00000000000a'),
          ('00000000-0000-0000-0000-0000000000e2', '00000000-0000-0000-0000-0000000000d2', '00000000-0000-0000-0000-0000000000b1', 2, 100, '00000000-0000-0000-0000-00000000000a');
        -- Parcela 1: R$ 50 pagos, mas só R$ 30 registrados como pagamento.
        INSERT INTO "Parcelas" VALUES
          ('00000000-0000-0000-0000-0000000000f1', '00000000-0000-0000-0000-0000000000d1', 1, current_date, 60, 50, '00000000-0000-0000-0000-00000000000a'),
          ('00000000-0000-0000-0000-0000000000f2', '00000000-0000-0000-0000-0000000000d1', 2, current_date + 30, 40, 0, '00000000-0000-0000-0000-00000000000a');
        INSERT INTO "Pagamentos" VALUES ('00000000-0000-0000-0000-0000000000f9', '00000000-0000-0000-0000-0000000000f1', 30, now(),
          '00000000-0000-0000-0000-0000000000a1', 'http://foto/recibo.jpg', '00000000-0000-0000-0000-00000000000a');
        """;

    [FactComBanco]
    public async Task Dados_do_modelo_antigo_sao_convertidos_sem_perda()
    {
        var conexao = await Banco.CriarAsync();
        try
        {
            await using (var db = Banco.Contexto(conexao))
            {
                var migrador = db.GetService<IMigrator>();
                await migrador.MigrateAsync("20261117020040_Inicial");
                await db.Database.ExecuteSqlRawAsync(DadosAntigos);
                await migrador.MigrateAsync(); // ModelagemNormalizada
            }

            var hoje = DateOnly.FromDateTime(DateTime.UtcNow);
            await using var a = Banco.Contexto(conexao, LojaA);

            // Situação da loja reproduzida pela assinatura (RN-03); duas lojas sem documento convivem.
            var assinaturas = await a.Assinaturas.Include(x => x.Mensalidades).ToDictionaryAsync(x => x.LojaId);
            Assert.Equal(SituacaoAssinatura.Atrasada, assinaturas[LojaA].Situacao(hoje));
            Assert.Equal(SituacaoAssinatura.EmTeste, assinaturas[LojaB].Situacao(hoje));

            // Estoque e avariados viraram movimentos; o disponível foi para o depósito da loja (IntegraVendasConsignadoEstoque).
            var movimentos = await a.MovimentosEstoque.ToListAsync();
            var produto = await a.Produtos.Include(p => p.Variacoes).SingleAsync(p => p.Id == Guid.Parse("00000000-0000-0000-0000-0000000000b1"));
            var panela = produto.VariacaoUnica;
            var locais = await a.LocaisEstoque.ToListAsync();
            var deposito = locais.Single(l => l.Tipo == TipoLocalEstoque.Deposito);
            var avariados = locais.Single(l => l.Tipo == TipoLocalEstoque.Avariados);
            Assert.Equal(7, Estoque.Saldo(movimentos, panela.Id, deposito.Id));
            Assert.Equal(1, Estoque.Saldo(movimentos, panela.Id, avariados.Id));

            // O preço voltou para o produto; a variação única não tem preço próprio nem cor/tamanho.
            Assert.Equal(100m, produto.Preco);
            Assert.True(panela.EhPadrao);
            Assert.Null(panela.PrecoProprio);

            // Endereço não se perdeu.
            var cliente = await a.Clientes.SingleAsync();
            Assert.Equal("Rua X, 10 - Centro", cliente.Endereco.Logradouro);

            // Valor pago mantido (30 registrados + 20 que só existiam na coluna) e a foto do recibo também.
            var venda = await a.Vendas.Include(v => v.Parcelas).ThenInclude(p => p.Pagamentos)
                .Include(v => v.Itens).ThenInclude(i => i.Ocorrencias)
                .SingleAsync(v => v.Id == Guid.Parse("00000000-0000-0000-0000-0000000000d1"));
            var parcela1 = venda.Parcelas.Single(p => p.Numero == 1);
            Assert.Equal(50m, parcela1.ValorPago);
            Assert.Contains(parcela1.Pagamentos, p => p.FotoReciboUrl == "http://foto/recibo.jpg");
            Assert.All(parcela1.Pagamentos, p => Assert.Equal(FormaPagamento.Dinheiro, p.Forma)); // antes só existia dinheiro
            Assert.Equal(ModalidadeVenda.Crediario, venda.Modalidade);

            // Venda devolvida continua devolvida (agora calculada pelas ocorrências).
            var devolvida = await a.Vendas.Include(v => v.Itens).ThenInclude(i => i.Ocorrencias)
                .SingleAsync(v => v.Id == Guid.Parse("00000000-0000-0000-0000-0000000000d2"));
            Assert.Equal(SituacaoVenda.Devolvida, devolvida.Situacao);

            // Localização pela metade foi limpa (CHECK novo), e as datas de sincronização não ficaram no ano 1.
            var dono = await a.Usuarios.SingleAsync();
            Assert.Null(dono.PartidaLatitude);
            Assert.True(dono.CriadoEm.Year > 2000);
        }
        finally
        {
            await Banco.ApagarAsync(conexao);
        }
    }
}
