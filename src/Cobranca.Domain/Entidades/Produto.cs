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
/// Seção 3: o catálogo é da loja. O produto é o modelo que aparece no catálogo (nome, categoria, foto, preço base).
/// O que tem estoque e vai na venda é a <see cref="Variacao"/> (cor e tamanho). Todo produto tem pelo menos uma;
/// produto sem cor nem tamanho tem só a variação "padrão".
/// O estoque NÃO fica aqui (seria dado derivado): é a soma dos <see cref="MovimentoEstoque"/> de cada variação em cada local.
/// </summary>
public class Produto : EntidadeDaLoja
{
    public Guid? CategoriaId { get; private set; }
    public string Nome { get; private set; } = "";
    /// <summary>Preço base: vale para as variações que não têm preço próprio.</summary>
    public decimal Preco { get; private set; }
    /// <summary>Endereço da foto no armazenamento de arquivos (o arquivo não vai no banco).</summary>
    public string? FotoUrl { get; private set; }
    /// <summary>RN-10: só histórico, não dá posse.</summary>
    public Guid CadastradoPorId { get; private set; }
    /// <summary>RN-13: produto com vendas não é excluído, só desativado.</summary>
    public bool Ativo { get; private set; } = true;

    private readonly List<Variacao> _variacoes = [];
    public IReadOnlyList<Variacao> Variacoes => _variacoes;

    private Produto() { }

    /// <summary>Cria o produto já com a variação padrão (sem cor nem tamanho).</summary>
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
        _variacoes.Add(new Variacao(this, null, null));
    }

    /// <summary>A variação sem cor nem tamanho, se existir.</summary>
    public Variacao? Padrao => _variacoes.FirstOrDefault(v => v.EhPadrao);

    /// <summary>
    /// Inclui uma cor/tamanho. Se o produto só tinha a variação padrão, ela é transformada nesta
    /// (assim o estoque que já existia continua contando, agora com cor/tamanho).
    /// </summary>
    public Variacao AdicionarVariacao(string? cor, string? tamanho, string? codigo = null, decimal? preco = null, string? fotoUrl = null)
    {
        Exigir(!string.IsNullOrWhiteSpace(cor) || !string.IsNullOrWhiteSpace(tamanho), "RN-09", "Informe a cor ou o tamanho.");
        if (_variacoes.Count == 1 && _variacoes[0].EhPadrao)
        {
            var unica = _variacoes[0];
            unica.Alterar(cor, tamanho, codigo, preco, fotoUrl);
            return unica;
        }
        var nova = new Variacao(this, cor, tamanho, codigo, preco, fotoUrl);
        _variacoes.Add(nova);
        return nova;
    }

    /// <summary>Uma cor/tamanho aparece uma vez só por produto (sem diferenciar maiúsculas).</summary>
    internal void GarantirUnica(Variacao v, string? cor, string? tamanho)
    {
        var chave = Variacao.Chave(cor, tamanho);
        Exigir(!_variacoes.Any(o => o != v && o.ChaveAtual == chave), "RN-09",
            $"Já existe a variação {Variacao.Descrever(cor, tamanho)} neste produto.");
    }

    /// <summary>A única variação do produto. Com várias, é preciso dizer qual (cor/tamanho).</summary>
    public Variacao VariacaoUnica
    {
        get
        {
            Exigir(_variacoes.Count == 1, "RN-09", $"O produto {Nome} tem variações: escolha a cor ou o tamanho.");
            return _variacoes[0];
        }
    }

    public void AlterarPreco(decimal preco)
    {
        ValidarPreco(preco);
        Preco = preco;
    }

    public void Alterar(string nome, Guid? categoriaId)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome), "RN-09", "O nome do produto é obrigatório.");
        Nome = nome.Trim();
        CategoriaId = categoriaId;
    }

    public void AlterarFoto(string? fotoUrl) => FotoUrl = fotoUrl;
    public void Desativar() => Ativo = false;
    public void Reativar() => Ativo = true;

    internal static void ValidarPreco(decimal preco)
    {
        Exigir(preco > 0, "RN-09", "O preço deve ser maior que zero.");
        Exigir(decimal.Round(preco, 2) == preco, "RN-21", "O preço tem no máximo 2 casas decimais.");
    }
}

/// <summary>
/// Uma versão vendável do produto: cor e/ou tamanho. É ela que tem estoque, entra na venda e na troca.
/// Preço e foto próprios são opcionais: vazios, valem os do produto.
/// </summary>
public class Variacao : EntidadeDaLoja
{
    public Guid ProdutoId { get; private set; }
    public string? Cor { get; private set; }
    public string? Tamanho { get; private set; }
    /// <summary>Código de barras ou referência do fornecedor (opcional).</summary>
    public string? Codigo { get; private set; }
    /// <summary>Preço só desta variação; vazio = preço do produto.</summary>
    public decimal? PrecoProprio { get; private set; }
    public string? FotoUrl { get; private set; }
    public bool Ativo { get; private set; } = true;

    public Produto Produto { get; private set; } = null!;

    /// <summary>RN-17: é este preço que fica congelado no item da venda.</summary>
    public decimal Preco => PrecoProprio ?? Produto.Preco;
    public bool EhPadrao => Cor is null && Tamanho is null;
    /// <summary>"Azul · Queen", "Azul", "Queen" ou "" na padrão.</summary>
    public string Descricao => Descrever(Cor, Tamanho);
    /// <summary>"Edredom Queen (Azul · Queen)" ou só o nome do produto na padrão.</summary>
    public string NomeCompleto => EhPadrao ? Produto.Nome : $"{Produto.Nome} ({Descricao})";
    /// <summary>Vende se ela e o produto estão ativos (RN-13).</summary>
    public bool PodeVender => Ativo && Produto.Ativo;

    internal string ChaveAtual => Chave(Cor, Tamanho);

    private Variacao() { }

    internal Variacao(Produto produto, string? cor, string? tamanho, string? codigo = null, decimal? preco = null, string? fotoUrl = null)
    {
        LojaId = produto.LojaId;
        ProdutoId = produto.Id;
        Produto = produto;
        Aplicar(cor, tamanho, codigo, preco, fotoUrl);
    }

    public void Alterar(string? cor, string? tamanho, string? codigo = null, decimal? preco = null, string? fotoUrl = null)
    {
        // A padrão só deixa de ser padrão; uma com cor/tamanho não pode virar padrão (ficaria ambígua).
        Exigir(EhPadrao || !string.IsNullOrWhiteSpace(cor) || !string.IsNullOrWhiteSpace(tamanho), "RN-09", "Informe a cor ou o tamanho.");
        Aplicar(cor, tamanho, codigo, preco, fotoUrl);
    }

    public void Desativar() => Ativo = false;
    public void Reativar() => Ativo = true;

    private void Aplicar(string? cor, string? tamanho, string? codigo, decimal? preco, string? fotoUrl)
    {
        var c = Limpar(cor);
        var t = Limpar(tamanho);
        Produto.GarantirUnica(this, c, t);
        if (preco is { } p) Produto.ValidarPreco(p);
        Cor = c;
        Tamanho = t;
        Codigo = Limpar(codigo);
        PrecoProprio = preco;
        FotoUrl = Limpar(fotoUrl);
    }

    private static string? Limpar(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    internal static string Chave(string? cor, string? tamanho) =>
        $"{cor?.Trim().ToLowerInvariant()}|{tamanho?.Trim().ToLowerInvariant()}";

    internal static string Descrever(string? cor, string? tamanho) =>
        string.Join(" · ", new[] { cor, tamanho }.Where(x => !string.IsNullOrWhiteSpace(x)));
}
