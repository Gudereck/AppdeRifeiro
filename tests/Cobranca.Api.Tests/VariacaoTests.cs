using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cobranca.Api.Endpoints;

namespace Cobranca.Api.Tests;

/// <summary>Produtos com cor, tamanho e voltagem: preço e estoque por variação.</summary>
[Collection("api")]
public class VariacaoApiTests(ApiFixture api)
{
    private static async Task<T> Ler<T>(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<T>(ApiFixture.Json))!;

    private static async Task<ProdutoResposta> CriarJogoDeCama(HttpClient dono) =>
        await Ler<ProdutoResposta>(await dono.PostAsJsonAsync("/produtos", new
        {
            nome = "Jogo de cama",
            preco = 150m,
            variacoes = new object[]
            {
                new { cor = "Azul", tamanho = "Casal", preco = 150m, estoqueInicial = 4 },
                new { cor = "Azul", tamanho = "Queen", preco = 189.90m, estoqueInicial = 2 },
                new { cor = "Branco", tamanho = "Casal", preco = 150m, estoqueInicial = 0 },
            },
        }));

    [FactComBanco]
    public async Task Dono_cria_produto_com_variacoes_e_o_vendedor_ve_preco_e_estoque_de_cada_uma()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var dono = await api.LogarAsync(loja.EmailDono);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);

        var criado = await CriarJogoDeCama(dono);
        var visto = await vendedor.GetFromJsonAsync<ProdutoResposta>($"/produtos/{criado.Id}", ApiFixture.Json);

        Assert.Equal(3, visto!.Variacoes.Count);
        Assert.Equal(150m, visto.Preco); // a partir de
        Assert.Equal(6, visto.Estoque);
        Assert.True(visto.PrecisaReposicao); // o branco casal acabou
        var queen = visto.Variacoes.Single(v => v.Tamanho == "Queen");
        Assert.Equal("Azul · Queen", queen.Descricao);
        Assert.Equal(189.90m, queen.Preco);
        Assert.Equal(2, queen.Estoque);
    }

    [FactComBanco]
    public async Task Venda_da_variacao_cobra_o_preco_dela_e_baixa_so_o_estoque_dela()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var dono = await api.LogarAsync(loja.EmailDono);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);
        var p = await CriarJogoDeCama(dono);
        var queen = p.Variacoes.Single(v => v.Tamanho == "Queen");

        var r = await vendedor.PostAsJsonAsync("/vendas", new
        {
            clienteId = loja.ClienteId, itens = new[] { new { produtoId = p.Id, variacaoId = queen.Id, quantidade = 1 } },
            entrada = 0, frequencia = "Mensal", quantidadeParcelas = 1,
        });

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var item = Assert.Single((await Ler<VendaCriadaResposta>(r)).Venda.Itens);
        Assert.Equal(189.90m, item.PrecoUnitario);
        Assert.Equal("Jogo de cama (Azul · Queen)", item.NomeProduto);
        var depois = await vendedor.GetFromJsonAsync<ProdutoResposta>($"/produtos/{p.Id}", ApiFixture.Json);
        Assert.Equal(1, depois!.Variacoes.Single(v => v.Id == queen.Id).Estoque);
        Assert.Equal(4, depois.Variacoes.Single(v => v.Cor == "Azul" && v.Tamanho == "Casal").Estoque);
    }

    [FactComBanco]
    public async Task Produto_com_variacoes_sem_dizer_qual_e_recusado()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var dono = await api.LogarAsync(loja.EmailDono);
        var p = await CriarJogoDeCama(dono);

        var r = await dono.PostAsJsonAsync("/vendas", new
        {
            clienteId = loja.ClienteId, itens = new[] { new { produtoId = p.Id, quantidade = 1 } },
            entrada = 0, frequencia = "Mensal", quantidadeParcelas = 1,
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
    }

    [FactComBanco]
    public async Task Dono_adiciona_muda_preco_e_desativa_variacao()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var dono = await api.LogarAsync(loja.EmailDono);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);
        var p = await CriarJogoDeCama(dono);

        var comNova = await Ler<ProdutoResposta>(await dono.PostAsJsonAsync($"/produtos/{p.Id}/variacoes",
            new { cor = "Azul", tamanho = "King", preco = 249.90m, estoqueInicial = 1 }));
        var king = comNova.Variacoes.Single(v => v.Tamanho == "King");
        var repetida = await dono.PostAsJsonAsync($"/produtos/{p.Id}/variacoes", new { cor = "azul", tamanho = "king", preco = 1m });
        (await dono.PutAsJsonAsync($"/variacoes/{king.Id}", new { cor = "Azul", tamanho = "King", preco = 259.90m })).EnsureSuccessStatusCode();
        (await dono.PostAsJsonAsync($"/variacoes/{king.Id}/entradas", new { quantidade = 3 })).EnsureSuccessStatusCode();
        var antes = await vendedor.GetFromJsonAsync<ProdutoResposta>($"/produtos/{p.Id}", ApiFixture.Json);
        (await dono.PostAsync($"/variacoes/{king.Id}/desativar", null)).EnsureSuccessStatusCode();
        var depois = await vendedor.GetFromJsonAsync<ProdutoResposta>($"/produtos/{p.Id}", ApiFixture.Json);
        var venda = await vendedor.PostAsJsonAsync("/vendas", new
        {
            clienteId = loja.ClienteId, itens = new[] { new { produtoId = p.Id, variacaoId = king.Id, quantidade = 1 } },
            entrada = 0, frequencia = "Mensal", quantidadeParcelas = 1,
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, repetida.StatusCode);
        var kingAntes = antes!.Variacoes.Single(v => v.Id == king.Id);
        Assert.Equal(259.90m, kingAntes.Preco);
        Assert.Equal(4, kingAntes.Estoque);
        Assert.DoesNotContain(depois!.Variacoes, v => v.Id == king.Id); // vendedor não vê variação desativada
        Assert.Equal(HttpStatusCode.UnprocessableEntity, venda.StatusCode); // RN-13
    }

    [FactComBanco]
    public async Task Vendedor_nao_mexe_em_variacao()
    {
        var loja = await LojaDeTeste.CriarAsync(api.Conexao);
        var dono = await api.LogarAsync(loja.EmailDono);
        var vendedor = await api.LogarAsync(loja.EmailVendedor);
        var p = await CriarJogoDeCama(dono);

        var add = await vendedor.PostAsJsonAsync($"/produtos/{p.Id}/variacoes", new { cor = "Rosa", preco = 1m });
        var preco = await vendedor.PutAsJsonAsync($"/variacoes/{p.Variacoes[0].Id}", new { cor = "Azul", tamanho = "Casal", preco = 1m });

        Assert.Equal(HttpStatusCode.Forbidden, add.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, preco.StatusCode);
    }
}
