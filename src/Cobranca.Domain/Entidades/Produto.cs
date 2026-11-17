using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>Seção 3: o catálogo é da loja.</summary>
public class Produto : EntidadeDaLoja
{
    public string Nome { get; private set; } = "";
    public decimal Preco { get; private set; }
    public string? FotoUrl { get; private set; }

    /// <summary>RN-12: pode ficar negativo por causa das vendas offline.</summary>
    public int Estoque { get; private set; }

    /// <summary>RN-48</summary>
    public int QuantidadeAvariada { get; private set; }

    /// <summary>RN-10: só histórico, não dá posse.</summary>
    public Guid CadastradoPorId { get; private set; }

    /// <summary>RN-13: produto com vendas não é excluído, só desativado.</summary>
    public bool Ativo { get; private set; } = true;

    private Produto() { }

    public Produto(Guid lojaId, string nome, decimal preco, int estoque, Guid cadastradoPorId, string? fotoUrl = null)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new RegraDeNegocioException("RN-09", "O nome do produto é obrigatório.");
        ValidarPreco(preco);

        LojaId = lojaId;
        Nome = nome.Trim();
        Preco = preco;
        Estoque = estoque;
        CadastradoPorId = cadastradoPorId;
        FotoUrl = fotoUrl;
    }

    public void AlterarPreco(decimal preco)
    {
        ValidarPreco(preco);
        Preco = preco;
    }

    /// <summary>RN-11</summary>
    public void BaixarEstoque(int quantidade) => Estoque -= quantidade;

    /// <summary>RN-12: alerta de reposição no painel do dono.</summary>
    public bool PrecisaReposicao => Estoque <= 0;

    public void Desativar() => Ativo = false;

    private static void ValidarPreco(decimal preco)
    {
        if (preco <= 0)
            throw new RegraDeNegocioException("RN-09", "O preço deve ser maior que zero.");
        if (decimal.Round(preco, 2) != preco)
            throw new RegraDeNegocioException("RN-21", "O preço tem no máximo 2 casas decimais.");
    }
}
