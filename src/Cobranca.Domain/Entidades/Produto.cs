using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>Categoria do catálogo (antes era texto livre, repetido em cada produto).</summary>
public class Categoria : EntidadeDaLoja
{
    public string Nome { get; private set; } = "";

    private Categoria() { }

    public Categoria(Guid lojaId, string nome)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome), "RN-09", "O nome da categoria é obrigatório.");
        LojaId = lojaId;
        Nome = nome.Trim();
    }
}

/// <summary>
/// Seção 3: o catálogo é da loja.
/// O estoque NÃO fica aqui (seria dado derivado): é a soma dos <see cref="MovimentoEstoque"/> de cada local.
/// </summary>
public class Produto : EntidadeDaLoja
{
    public Guid? CategoriaId { get; private set; }
    public string Nome { get; private set; } = "";
    public decimal Preco { get; private set; }
    /// <summary>Endereço da foto no armazenamento de arquivos (o arquivo não vai no banco).</summary>
    public string? FotoUrl { get; private set; }
    /// <summary>RN-10: só histórico, não dá posse.</summary>
    public Guid CadastradoPorId { get; private set; }
    /// <summary>RN-13: produto com vendas não é excluído, só desativado.</summary>
    public bool Ativo { get; private set; } = true;

    private Produto() { }

    public Produto(Guid lojaId, string nome, decimal preco, Guid cadastradoPorId, Guid? categoriaId = null, string? fotoUrl = null)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome), "RN-09", "O nome do produto é obrigatório.");
        ValidarPreco(preco);
        LojaId = lojaId;
        Nome = nome.Trim();
        Preco = preco;
        CadastradoPorId = cadastradoPorId;
        CategoriaId = categoriaId;
        FotoUrl = fotoUrl;
    }

    public void AlterarPreco(decimal preco)
    {
        ValidarPreco(preco);
        Preco = preco;
    }

    public void AlterarFoto(string? fotoUrl) => FotoUrl = fotoUrl;

    public void AlterarNome(string nome)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome), "RN-09", "O nome do produto é obrigatório.");
        Nome = nome.Trim();
    }

    public void DefinirCategoria(Categoria? categoria)
    {
        if (categoria is not null) ExigirMesmaLoja(LojaId, categoria, "RN-02");
        CategoriaId = categoria?.Id;
    }
    public void Desativar() => Ativo = false;
    public void Reativar() => Ativo = true;

    private static void ValidarPreco(decimal preco)
    {
        Exigir(preco > 0, "RN-09", "O preço deve ser maior que zero.");
        Exigir(decimal.Round(preco, 2) == preco, "RN-21", "O preço tem no máximo 2 casas decimais.");
    }
}
