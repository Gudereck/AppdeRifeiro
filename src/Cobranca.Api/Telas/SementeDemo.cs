using Cobranca.Api.Autenticacao;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Telas;

/// <summary>
/// Enche um banco vazio com lojas de exemplo para desenvolvimento e demonstração:
///   dotnet run --project src/Cobranca.Api -- semente
/// Todas as contas de exemplo usam a senha 123456. Nunca rode isto num banco de verdade.
/// As datas são relativas a hoje, para a rota e os atrasos sempre terem o que mostrar.
/// </summary>
public static class SementeDemo
{
    public const string SenhaDemo = "123456";

    public static async Task<int> Executar(IServiceProvider servicos)
    {
        using var escopo = servicos.CreateScope();
        var db = escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>();
        await db.Database.MigrateAsync();

        if (await db.Lojas.AnyAsync())
        {
            Console.WriteLine("O banco já tem lojas. A semente só roda num banco vazio.");
            return 1;
        }

        var hoje = DateOnly.FromDateTime(DateTime.Now);
        DateTime Dia(int dias, int hora = 10) => DateTime.SpecifyKind(hoje.AddDays(dias).ToDateTime(new TimeOnly(hora, 0)), DateTimeKind.Utc);
        var hash = Senhas.GerarHash(SenhaDemo);

        // ------------------------------------------------ Planos e lojas
        var padrao = new Plano("Padrão", 149.90m);
        var basico = new Plano("Básico", 99.90m);
        db.Planos.AddRange(padrao, basico);

        Loja NovaLoja(string nome, string doc, string cidade, int criadaHa) => new(nome, doc, cidade, "SP", Dia(-criadaHa));
        var principal = NovaLoja("Casa & Conforto Enxovais e Utilidades", "12345678000190", "São Paulo", 260);
        principal.ConfigurarMultaEJuros(false, 2m, 1m);
        principal.DefinirMinutosPorVisita(12);
        var lar = NovaLoja("Lar Doce Lar Utilidades", "22345678000191", "Guarulhos", 200);
        var bazar = NovaLoja("Bazar da Neide", "32345678000192", "Osasco", 5);
        var bomPreco = NovaLoja("Enxovais Bom Preço", "42345678000193", "Santo André", 150);
        var casaBela = NovaLoja("Casa Bela Porta a Porta", "52345678000194", "Mogi das Cruzes", 300);
        db.Lojas.AddRange(principal, lar, bazar, bomPreco, casaBela);

        Assinatura Assinar(Loja l, Plano p, int inicioHa, int diasTeste, Func<Mensalidade, bool> pagar, DateOnly? ate = null)
        {
            var a = new Assinatura(l.Id, p.Id, hoje.AddDays(-inicioHa), diasTeste, 5);
            Leitura.GerarMensalidadesDevidas(a, p, ate ?? hoje);
            foreach (var m in a.Mensalidades.Where(pagar)) m.RegistrarPagamento(m.Vencimento.AddDays(-1));
            db.Assinaturas.Add(a);
            return a;
        }
        Assinar(principal, padrao, 260, 14, _ => true);                               // em dia
        var assinaturaLar = Assinar(lar, basico, 200, 14, _ => false);                // pagamentos logo abaixo
        Assinar(bazar, basico, 5, 14, _ => true);                                     // em teste
        Assinar(bomPreco, basico, 150, 14, _ => true);                                // em dia
        Assinar(casaBela, padrao, 300, 14, _ => true, hoje.AddDays(-60)).Cancelar(Dia(-60)); // cancelada

        // Lar Doce Lar: pagou tudo menos a última mensalidade vencida → atrasada
        var vencidasLar = assinaturaLar.Mensalidades.Where(m => m.Vencimento < hoje).OrderBy(m => m.Vencimento).ToList();
        foreach (var m in vencidasLar.SkipLast(1)) m.RegistrarPagamento(m.Vencimento.AddDays(-1));

        // ------------------------------------------------ Pessoas
        Usuario Pessoa(Loja l, string nome, string email, PerfilUsuario perfil)
        {
            var u = new Usuario(l.Id, nome, email, hash, perfil);
            db.Usuarios.Add(u);
            return u;
        }
        var dono = Pessoa(principal, "Gustavo Almeida", "gustavo@casaeconforto.com.br", PerfilUsuario.Dono);
        var carlos = Pessoa(principal, "Carlos Eduardo Mendes", "carlos.rota@casaeconforto.com.br", PerfilUsuario.Vendedor);
        carlos.DefinirExpediente(new TimeOnly(8, 30), new TimeOnly(17, 30));
        carlos.DefinirPartida(-23.5489, -46.6388, "Depósito Central — Av. Celso Garcia, 820");
        var fernanda = Pessoa(principal, "Fernanda Rocha Lima", "fernanda.rota@casaeconforto.com.br", PerfilUsuario.Vendedor);
        fernanda.DefinirExpediente(new TimeOnly(8, 0), new TimeOnly(17, 0));
        fernanda.DefinirPartida(-23.5201, -46.5920, "Base Zona Norte — Rua Voluntários da Pátria, 1410");
        Pessoa(principal, "Roberto Alves", "roberto.antigo@casaeconforto.com.br", PerfilUsuario.Vendedor).Desativar(); // RN-07
        Pessoa(lar, "Márcia Lopes", "dono2@exemplo.com.br", PerfilUsuario.Dono);
        Pessoa(bazar, "Neide Martins", "dono3@exemplo.com.br", PerfilUsuario.Dono);
        Pessoa(bomPreco, "Paulo Teixeira", "dono4@exemplo.com.br", PerfilUsuario.Dono);
        Pessoa(casaBela, "Rita Campos", "dono5@exemplo.com.br", PerfilUsuario.Dono);

        // ------------------------------------------------ Estoque
        var deposito = LocalEstoque.Deposito(principal.Id);
        var avariados = LocalEstoque.Avariados(principal.Id);
        var carroCarlos = LocalEstoque.DoVendedor(carlos);
        var carroFernanda = LocalEstoque.DoVendedor(fernanda);
        db.LocaisEstoque.AddRange(deposito, avariados, carroCarlos, carroFernanda);
        foreach (var l in new[] { lar, bazar, bomPreco, casaBela })
            db.LocaisEstoque.AddRange(LocalEstoque.Deposito(l.Id), LocalEstoque.Avariados(l.Id));

        var categorias = new[] { "Cozinha", "Cama & Enxoval", "Banho", "Mesa Posta" }
            .ToDictionary(n => n, n => new Categoria(principal.Id, n));
        db.Categorias.AddRange(categorias.Values);

        Produto Item(string nome, string categoria, decimal preco, int entrada, int paraCarlos, int paraFernanda, int avaria = 0)
        {
            var p = new Produto(principal.Id, nome, preco, dono.Id, categorias[categoria].Id);
            db.Produtos.Add(p);
            Estocar(p.Padrao!, entrada, paraCarlos, paraFernanda, avaria);
            return p;
        }

        // Estoque de uma variação: entra no depósito, uma parte vai para o carro de cada vendedor
        void Estocar(Variacao p, int entrada, int paraCarlos, int paraFernanda, int avaria = 0)
        {
            db.MovimentosEstoque.Add(MovimentoEstoque.Entrada(p, deposito, entrada, dono.Id));
            foreach (var (carro, qtd) in new[] { (carroCarlos, paraCarlos), (carroFernanda, paraFernanda) })
            {
                if (qtd == 0) continue;
                var t = new Transferencia(deposito, carro, Dia(-45), dono.Id);
                db.Transferencias.Add(t);
                var (saida, chegada) = t.Mover(p, qtd);
                db.MovimentosEstoque.AddRange(saida, chegada);
            }
            if (avaria > 0)
            {
                var (s, e) = MovimentoEstoque.Avaria(p, deposito, avariados, avaria, dono.Id);
                db.MovimentosEstoque.AddRange(s, e);
            }
        }
        var turim = Item("Jogo de Panelas Antiaderente 7 Peças Turim", "Cozinha", 289.90m, 12, 4, 2, avaria: 1);
        var edredom = Item("Edredom Casal Queen Dupla Face 400 Fios", "Cama & Enxoval", 198.00m, 3, 3, 0);
        var toalhas = Item("Kit 6 Toalhas de Banho Banhão Fio Penteado", "Banho", 159.50m, 25, 10, 6, avaria: 2);
        var faqueiro = Item("Faqueiro Inox 42 Peças com Maleta de Madeira", "Mesa Posta", 240.00m, 1, 0, 1);
        var lencol = Item("Jogo de Lençol King 4 Peças Percal 300 Fios", "Cama & Enxoval", 175.00m, 15, 5, 3);
        var pressao = Item("Panela de Pressão Fechamento Externo 4,5L", "Cozinha", 145.00m, 10, 4, 2, avaria: 1);

        // Produto com cor e tamanho: cada combinação tem o próprio estoque (o casal sai mais barato)
        var jogoCama = new Produto(principal.Id, "Jogo de Cama Malha 100% Algodão", 129.90m, dono.Id, categorias["Cama & Enxoval"].Id);
        db.Produtos.Add(jogoCama);
        foreach (var (cor, tamanho, preco, entrada, carlosQtd, fernandaQtd) in new (string, string, decimal?, int, int, int)[]
        {
            ("Azul", "Queen", null, 6, 2, 1), ("Azul", "Casal", 109.90m, 4, 1, 1),
            ("Cinza", "Queen", null, 5, 2, 0), ("Rosa", "Casal", 109.90m, 3, 0, 2),
        })
            Estocar(jogoCama.AdicionarVariacao(cor, tamanho, preco: preco), entrada, carlosQtd, fernandaQtd);

        // ------------------------------------------------ Clientes
        Cliente Freguês(Usuario vendedor, string nome, string tel, string rua, string num, string? compl, string bairro, string refer, double? lat, double? lng)
        {
            var c = new Cliente(Guid.CreateVersion7(), principal.Id, vendedor.Id, nome, tel,
                new Endereco(rua, num, bairro, "São Paulo", "SP", compl, null, refer));
            if (lat is { } a && lng is { } b) c.DefinirLocalizacao(a, b);
            db.Clientes.Add(c);
            return c;
        }
        var maria = Freguês(carlos, "Dona Maria Aparecida Santos", "(11) 98765-4321", "Rua das Camélias", "142", null, "Vila Formosa", "Portão verde ao lado da padaria Estrela", -23.5641, -46.5442);
        var joao = Freguês(carlos, "Sr. João Batista Oliveira", "(11) 99123-8899", "Av. Sapopemba", "3190", "Casa 2", "Água Rasa", "Frente ao ponto de ônibus da praça", -23.5698, -46.5612);
        var luciana = Freguês(carlos, "Luciana Ferreira da Silva", "(11) 97411-2030", "Rua Pretória", "88", "Apto 12B", "Vila Carrão", "Interfone 12B, cobrar após as 10h", -23.5532, -46.5318);
        Freguês(carlos, "Raimundo Nonato Costa", "(11) 96332-1104", "Travessa São Bento", "19", "Fundos", "Tatuapé", "Ainda sem o ponto no mapa", null, null);
        var sonia = Freguês(fernanda, "Sônia Regina Moraes", "(11) 98220-5541", "Rua Dr. César", "710", null, "Santana", "Salão de Cabeleireiro Sônia", -23.5018, -46.6289);
        var claudio = Freguês(fernanda, "Cláudio Henrique Souza", "(11) 99540-1280", "Rua Alfredo Pujol", "312", null, "Santana", "Oficina mecânica no térreo", -23.4985, -46.6311);

        // O dono também vende: tem carteira própria e sai da loja para a rota dele
        dono.DefinirPartida(-23.5405, -46.5762, "Loja — Tatuapé");
        var cida = Freguês(dono, "Dona Cida Rodrigues", "(11) 98111-2233", "Rua Tuiuti", "1210", null, "Tatuapé", "Casa amarela de esquina", -23.5398, -46.5781);
        var valdir = Freguês(dono, "Seu Valdir Pereira", "(11) 97222-3344", "Rua da Mooca", "2480", "Fundos", "Mooca", "Ao lado da farmácia", -23.5507, -46.5965);

        // ------------------------------------------------ Vendas
        void Registrar(Venda v, LocalEstoque carro)
        {
            db.Vendas.Add(v);
            db.MovimentosEstoque.AddRange(v.GerarSaidasDeEstoque(carro));
        }
        void Pagar(Parcela p, decimal valor, FormaPagamento forma, Usuario quem, int quandoDias) =>
            p.RegistrarPagamento(Guid.CreateVersion7(), valor, forma, Dia(quandoDias, 11), quem.Id);
        Venda Crediario(Cliente c, Usuario v, int criadaHa, decimal entrada, FrequenciaParcelas f, int qtd, int primeiroVencimento, params ItemNovo[] itens) =>
            Venda.Criar(Guid.CreateVersion7(), SituacaoAssinatura.Ativa, c, v.Id, Dia(-criadaHa), itens, entrada, f, qtd, hoje.AddDays(primeiroVencimento));
        Venda Consignado(Cliente c, Usuario v, int criadaHa, int acertoEm, params ItemNovo[] itens) =>
            Venda.CriarConsignado(Guid.CreateVersion7(), SituacaoAssinatura.Ativa, c, v.Id, Dia(-criadaHa), itens, hoje.AddDays(acertoEm));

        // Crediário
        var vendaMaria = Crediario(maria, carlos, 40, 34.50m, FrequenciaParcelas.Mensal, 3, -37, new(pressao, 1), new(toalhas, 1));
        Registrar(vendaMaria, carroCarlos);
        Pagar(vendaMaria.Parcelas[0], 90m, FormaPagamento.Dinheiro, carlos, -37);
        Pagar(vendaMaria.Parcelas[1], 40m, FormaPagamento.Pix, carlos, -7);   // parcial: segue atrasada

        var vendaJoao = Crediario(joao, carlos, 20, 49.40m, FrequenciaParcelas.Quinzenal, 4, -15, new(turim, 1), new(toalhas, 1));
        Registrar(vendaJoao, carroCarlos);
        Pagar(vendaJoao.Parcelas[0], 100m, FormaPagamento.Dinheiro, carlos, -15); // a 2ª vence hoje

        var vendaLuciana = Crediario(luciana, carlos, 14, 0m, FrequenciaParcelas.Mensal, 3, -12, new ItemNovo(edredom, 1));
        Registrar(vendaLuciana, carroCarlos);                                  // atrasada há 12 dias

        var vendaSonia = Crediario(sonia, fernanda, 62, 100m, FrequenciaParcelas.Mensal, 2, -60, new ItemNovo(faqueiro, 1));
        Registrar(vendaSonia, carroFernanda);
        Pagar(vendaSonia.Parcelas[0], 70m, FormaPagamento.Pix, fernanda, -60);
        Pagar(vendaSonia.Parcelas[1], 70m, FormaPagamento.Credito, fernanda, -30); // quitada

        var vendaClaudio = Crediario(claudio, fernanda, 10, 25m, FrequenciaParcelas.Semanal, 2, -3, new ItemNovo(pressao, 1));
        Registrar(vendaClaudio, carroFernanda);                                // atrasada há 3 dias

        // Consignado
        Registrar(Consignado(joao, carlos, 15, 0, new(toalhas, 2), new(lencol, 1)), carroCarlos);   // acerto hoje
        Registrar(Consignado(maria, carlos, 20, -5, new(pressao, 1), new(toalhas, 2)), carroCarlos); // acerto atrasado
        Registrar(Consignado(luciana, carlos, 7, 8, new ItemNovo(turim, 1)), carroCarlos);          // acerto futuro

        var consignadoSonia = Consignado(sonia, fernanda, 25, -7, new ItemNovo(toalhas, 3));
        Registrar(consignadoSonia, carroFernanda);
        var acerto = consignadoSonia.Acertar(Guid.CreateVersion7(), Dia(-7, 16), fernanda.Id,
            [new ResultadoItemAcerto(consignadoSonia.Itens[0], 2)], desconto: 19m);
        db.MovimentosEstoque.AddRange(acerto.GerarRetornos(carroFernanda));
        Pagar(consignadoSonia.Parcelas[0], 200m, FormaPagamento.Pix, fernanda, -7); // ficou devendo R$ 100

        // Vendas do próprio dono: a mercadoria sai do depósito
        var vendaCida = Crediario(cida, dono, 12, 25m, FrequenciaParcelas.Mensal, 3, -10, new ItemNovo(lencol, 1));
        Registrar(vendaCida, deposito);                                        // atrasada há 10 dias
        Registrar(Consignado(valdir, dono, 10, 0, new(toalhas, 1), new(turim, 1)), deposito);      // acerto hoje

        await db.SaveChangesAsync();

        Console.WriteLine("Lojas de exemplo criadas. Contas (senha " + SenhaDemo + "):");
        Console.WriteLine("  dono:      gustavo@casaeconforto.com.br");
        Console.WriteLine("  vendedor:  carlos.rota@casaeconforto.com.br, fernanda.rota@casaeconforto.com.br");
        Console.WriteLine("  outras lojas: dono2@exemplo.com.br a dono5@exemplo.com.br");
        return 0;
    }
}
