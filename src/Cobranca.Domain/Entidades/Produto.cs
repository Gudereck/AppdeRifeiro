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
/// Seção 3: o catálogo é da loja. O produto é o modelo (nome, categoria, foto); o que se vende e se conta no
/// estoque é a <see cref="Variacao"/> (cor, tamanho, voltagem e preço). Todo produto tem ao menos uma variação:
/// o que não varia tem uma só, a "padrão", sem cor, tamanho nem voltagem.
/// O estoque NÃO fica aqui (seria dado derivado): é a soma dos <see cref="MovimentoEstoque"/>.
/// </summary>
public class Produto : EntidadeDaLoja
{
    public Guid? CategoriaId { get; private set; }
    public string Nome { get; private set; } = "";
    /// <summary>Endereço da foto no armazenamento de arquivos (o arquivo não vai no banco).</summary>
    public string? FotoUrl { get; private set; }
    /// <summary>RN-10: só histórico, não dá posse.</summary>
    public Guid CadastradoPorId { get; private set; }
    /// <summary>RN-13: produto com vendas não é excluído, só desativado.</summary>
    public bool Ativo { get; private set; } = true;

    private readonly List<Variacao> _variacoes = [];
    public IReadOnlyList<Variacao> Variacoes => _variacoes;

    private Produto() { }

    /// <summary>Cria o produto com a variação padrão, no preço informado.</summary>
    public Produto(Guid lojaId, string nome, decimal preco, Guid cadastradoPorId, Guid? categoriaId = null, string? fotoUrl = null)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome), "RN-09", "O nome do produto é obrigatório.");
        LojaId = lojaId;
        Nome = nome.Trim();
        CadastradoPorId = cadastradoPorId;
        CategoriaId = categoriaId;
        FotoUrl = fotoUrl;
        _variacoes.Add(new Variacao(this, "", "", "", preco));
    }

    /// <summary>A única variação do produto. Para produto com várias, é preciso dizer qual.</summary>
    public Variacao VariacaoUnica
    {
        get
        {
            Exigir(_variacoes.Count == 1, "RN-09", $"O produto {Nome} tem variações: escolha a cor, o tamanho ou a voltagem.");
            return _variacoes[0];
        }
    }

    /// <summary>Menor preço entre as variações ativas (o "a partir de" do catálogo).</summary>
    public decimal PrecoAPartirDe =>
        _variacoes.Count == 0 ? 0 : (_variacoes.Any(v => v.Ativo) ? _variacoes.Where(v => v.Ativo) : _variacoes).Min(v => v.Preco);

    /// <summary>Nova combinação de cor, tamanho e voltagem. Não pode repetir uma que já existe no produto.</summary>
    public Variacao AdicionarVariacao(string? cor, string? tamanho, string? voltagem, decimal preco)
    {
        var v = new Variacao(this, cor, tamanho, voltagem, preco);
        ExigirSemRepetir(v.Cor, v.Tamanho, v.Voltagem, null);
        _variacoes.Add(v);
        return v;
    }

    internal void ExigirSemRepetir(string cor, string tamanho, string voltagem, Variacao? exceto) =>
        Exigir(!_variacoes.Any(x => x != exceto
                                    && string.Equals(x.Cor, cor, StringComparison.OrdinalIgnoreCase)
                                    && string.Equals(x.Tamanho, tamanho, StringComparison.OrdinalIgnoreCase)
                                    && string.Equals(x.Voltagem, voltagem, StringComparison.OrdinalIgnoreCase)),
            "RN-09", "Já existe uma variação com essa cor, tamanho e voltagem.");

    /// <summary>Muda o preço quando o produto tem uma variação só (atalho da tela de produtos).</summary>
    public void AlterarPreco(decimal preco) => VariacaoUnica.AlterarPreco(preco);

    public void Alterar(string nome, Guid? categoriaId)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome), "RN-09", "O nome do produto é obrigatório.");
        Nome = nome.Trim();
        CategoriaId = categoriaId;
    }

    public void AlterarFoto(string? fotoUrl) => FotoUrl = fotoUrl;
    public void Desativar() => Ativo = false;
    public void Reativar() => Ativo = true;
}

/// <summary>
/// Uma combinação vendável do produto: cor, tamanho e voltagem (cada um opcional) e o preço dela.
/// Vazio quer dizer "não se aplica". RN-13: com vendas, não é excluída, só desativada.
/// </summary>
public class Variacao : EntidadeDaLoja
{
    public const int TamanhoMaximoTexto = 40;

    public Guid ProdutoId { get; private set; }
    public string Cor { get; private set; } = "";
    public string Tamanho { get; private set; } = "";
    public string Voltagem { get; private set; } = "";
    public decimal Preco { get; private set; }
    public bool Ativo { get; private set; } = true;

    private Variacao() { }

    internal Variacao(Produto produto, string? cor, string? tamanho, string? voltagem, decimal preco)
    {
        LojaId = produto.LojaId;
        ProdutoId = produto.Id;
        (Cor, Tamanho, Voltagem) = (Limpar(cor), Limpar(tamanho), Limpar(voltagem));
        AlterarPreco(preco);
    }

    /// <summary>"Azul · Casal · 220V". Vazio na variação padrão.</summary>
    public string Descricao => string.Join(" · ", new[] { Cor, Tamanho, Voltagem }.Where(t => t.Length > 0));

    public bool EhPadrao => Cor.Length == 0 && Tamanho.Length == 0 && Voltagem.Length == 0;

    /// <summary>RN-17: mudar o preço não mexe nas vendas já feitas (o item guarda o preço da época).</summary>
    public void AlterarPreco(decimal preco)
    {
        Exigir(preco > 0, "RN-09", "O preço deve ser maior que zero.");
        Exigir(decimal.Round(preco, 2) == preco, "RN-21", "O preço tem no máximo 2 casas decimais.");
        Preco = preco;
    }

    public void Alterar(Produto produto, string? cor, string? tamanho, string? voltagem, decimal preco)
    {
        Exigir(produto.Id == ProdutoId, "RN-02", "A variação é de outro produto.");
        var (c, t, v) = (Limpar(cor), Limpar(tamanho), Limpar(voltagem));
        produto.ExigirSemRepetir(c, t, v, this);
        AlterarPreco(preco);
        (Cor, Tamanho, Voltagem) = (c, t, v);
    }

    public void Desativar() => Ativo = false;
    public void Reativar() => Ativo = true;

    /// <summary>"220v" e "220 V" viram "220V": a mesma voltagem não aparece duas vezes.</summary>
    private static string Limpar(string? texto)
    {
        var t = string.Join(' ', (texto ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (System.Text.RegularExpressions.Regex.IsMatch(t, @"^\d+\s?[vV]$")) t = t.Replace(" ", "").ToUpperInvariant();
        Exigir(t.Length <= TamanhoMaximoTexto, "RN-09", $"Cor, tamanho e voltagem têm no máximo {TamanhoMaximoTexto} letras.");
        return t;
    }
}

/// <summary>
/// Cada entrada ou saída física de mercadoria. O estoque é a soma destes movimentos,
/// o que também dá o histórico de onde cada unidade foi parar.
/// Quantidade positiva entra, negativa sai.
/// </summary>
public class MovimentoEstoque : EntidadeDaLoja
{
    /// <summary>Gravado junto da variação para somar o estoque do produto; o banco garante que combinam.</summary>
    public Guid ProdutoId { get; private set; }
    public Guid VariacaoId { get; private set; }
    public TipoMovimentoEstoque Tipo { get; private set; }
    public LocalEstoque Local { get; private set; }
    public int Quantidade { get; private set; }
    /// <summary>Preenchido nas saídas por venda (um movimento por item).</summary>
    public Guid? ItemVendaId { get; private set; }
    /// <summary>Preenchido nas trocas, devoluções e avarias vindas de uma ocorrência.</summary>
    public Guid? OcorrenciaId { get; private set; }
    public Guid UsuarioId { get; private set; }

    private MovimentoEstoque() { }

    private MovimentoEstoque(Guid lojaId, Guid produtoId, Guid variacaoId, TipoMovimentoEstoque tipo, LocalEstoque local, int quantidade,
        Guid usuarioId, Guid? itemVendaId = null, Guid? ocorrenciaId = null)
    {
        Exigir(quantidade != 0, "RN-11", "O movimento precisa ter quantidade.");
        LojaId = lojaId;
        ProdutoId = produtoId;
        VariacaoId = variacaoId;
        Tipo = tipo;
        Local = local;
        Quantidade = quantidade;
        UsuarioId = usuarioId;
        ItemVendaId = itemVendaId;
        OcorrenciaId = ocorrenciaId;
    }

    public static MovimentoEstoque Entrada(Variacao v, int quantidade, Guid usuarioId)
    {
        Exigir(quantidade > 0, "RN-11", "A entrada deve ser positiva.");
        return new(v.LojaId, v.ProdutoId, v.Id, TipoMovimentoEstoque.Entrada, LocalEstoque.Disponivel, quantidade, usuarioId);
    }

    /// <summary>Produto de variação única.</summary>
    public static MovimentoEstoque Entrada(Produto p, int quantidade, Guid usuarioId) => Entrada(p.VariacaoUnica, quantidade, usuarioId);

    public static MovimentoEstoque Ajuste(Variacao v, int diferenca, Guid usuarioId) =>
        new(v.LojaId, v.ProdutoId, v.Id, TipoMovimentoEstoque.Ajuste, LocalEstoque.Disponivel, diferenca, usuarioId);

    /// <summary>RN-11: a venda baixa o estoque da variação vendida.</summary>
    internal static MovimentoEstoque SaidaPorVenda(ItemVenda item, Guid usuarioId) =>
        new(item.LojaId, item.ProdutoId, item.VariacaoId, TipoMovimentoEstoque.Venda, LocalEstoque.Disponivel, -item.Quantidade, usuarioId, itemVendaId: item.Id);

    /// <summary>RN-48: unidades saem do disponível e entram no avariado.</summary>
    public static (MovimentoEstoque saida, MovimentoEstoque entrada) Avaria(Variacao v, int quantidade, Guid usuarioId, Guid? ocorrenciaId = null)
    {
        Exigir(quantidade > 0, "RN-48", "Informe quantas unidades têm defeito.");
        return (new(v.LojaId, v.ProdutoId, v.Id, TipoMovimentoEstoque.Avaria, LocalEstoque.Disponivel, -quantidade, usuarioId, ocorrenciaId: ocorrenciaId),
                new(v.LojaId, v.ProdutoId, v.Id, TipoMovimentoEstoque.Avaria, LocalEstoque.Avariado, quantidade, usuarioId, ocorrenciaId: ocorrenciaId));
    }

    /// <summary>Produto de variação única.</summary>
    public static (MovimentoEstoque saida, MovimentoEstoque entrada) Avaria(Produto p, int quantidade, Guid usuarioId) =>
        Avaria(p.VariacaoUnica, quantidade, usuarioId);

    /// <summary>RN-48/49: o que foi devolvido volta ao disponível ou vai para o avariado (a mesma variação do item).</summary>
    public static MovimentoEstoque Retorno(Ocorrencia o, ItemVenda item, int quantidade, bool comDefeito, Guid usuarioId) =>
        new(o.LojaId, item.ProdutoId, item.VariacaoId, o.Tipo == TipoOcorrencia.Devolucao ? TipoMovimentoEstoque.Devolucao : TipoMovimentoEstoque.Troca,
            comDefeito ? LocalEstoque.Avariado : LocalEstoque.Disponivel, quantidade, usuarioId, ocorrenciaId: o.Id);

    /// <summary>Na troca, a variação nova sai do disponível.</summary>
    public static MovimentoEstoque SaidaPorTroca(Ocorrencia o, Variacao nova, int quantidade, Guid usuarioId) =>
        new(o.LojaId, nova.ProdutoId, nova.Id, TipoMovimentoEstoque.Troca, LocalEstoque.Disponivel, -quantidade, usuarioId, ocorrenciaId: o.Id);
}
