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
/// O estoque NÃO fica aqui (seria dado derivado): é a soma dos <see cref="MovimentoEstoque"/>.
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

    /// <summary>RN-17: mudar o preço não mexe nas vendas já feitas (o item guarda o preço da época).</summary>
    public void Alterar(string nome, decimal preco, Guid? categoriaId)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome), "RN-09", "O nome do produto é obrigatório.");
        ValidarPreco(preco);
        Nome = nome.Trim();
        Preco = preco;
        CategoriaId = categoriaId;
    }

    public void AlterarFoto(string? fotoUrl) => FotoUrl = fotoUrl;
    public void Desativar() => Ativo = false;
    public void Reativar() => Ativo = true;

    private static void ValidarPreco(decimal preco)
    {
        Exigir(preco > 0, "RN-09", "O preço deve ser maior que zero.");
        Exigir(decimal.Round(preco, 2) == preco, "RN-21", "O preço tem no máximo 2 casas decimais.");
    }
}

/// <summary>
/// Cada entrada ou saída física de mercadoria. O estoque é a soma destes movimentos,
/// o que também dá o histórico de onde cada unidade foi parar.
/// Quantidade positiva entra, negativa sai.
/// </summary>
public class MovimentoEstoque : EntidadeDaLoja
{
    public Guid ProdutoId { get; private set; }
    public TipoMovimentoEstoque Tipo { get; private set; }
    public LocalEstoque Local { get; private set; }
    public int Quantidade { get; private set; }
    /// <summary>Preenchido nas saídas por venda (um movimento por item).</summary>
    public Guid? ItemVendaId { get; private set; }
    /// <summary>Preenchido nas trocas, devoluções e avarias vindas de uma ocorrência.</summary>
    public Guid? OcorrenciaId { get; private set; }
    public Guid UsuarioId { get; private set; }

    private MovimentoEstoque() { }

    private MovimentoEstoque(Guid lojaId, Guid produtoId, TipoMovimentoEstoque tipo, LocalEstoque local, int quantidade,
        Guid usuarioId, Guid? itemVendaId = null, Guid? ocorrenciaId = null)
    {
        Exigir(quantidade != 0, "RN-11", "O movimento precisa ter quantidade.");
        LojaId = lojaId;
        ProdutoId = produtoId;
        Tipo = tipo;
        Local = local;
        Quantidade = quantidade;
        UsuarioId = usuarioId;
        ItemVendaId = itemVendaId;
        OcorrenciaId = ocorrenciaId;
    }

    public static MovimentoEstoque Entrada(Produto p, int quantidade, Guid usuarioId)
    {
        Exigir(quantidade > 0, "RN-11", "A entrada deve ser positiva.");
        return new(p.LojaId, p.Id, TipoMovimentoEstoque.Entrada, LocalEstoque.Disponivel, quantidade, usuarioId);
    }

    public static MovimentoEstoque Ajuste(Produto p, int diferenca, Guid usuarioId) =>
        new(p.LojaId, p.Id, TipoMovimentoEstoque.Ajuste, LocalEstoque.Disponivel, diferenca, usuarioId);

    /// <summary>RN-11: a venda baixa o estoque.</summary>
    internal static MovimentoEstoque SaidaPorVenda(ItemVenda item, Guid usuarioId) =>
        new(item.LojaId, item.ProdutoId, TipoMovimentoEstoque.Venda, LocalEstoque.Disponivel, -item.Quantidade, usuarioId, itemVendaId: item.Id);

    /// <summary>RN-48: uma unidade sai do disponível e entra no avariado.</summary>
    public static (MovimentoEstoque saida, MovimentoEstoque entrada) Avaria(Produto p, int quantidade, Guid usuarioId, Guid? ocorrenciaId = null)
    {
        Exigir(quantidade > 0, "RN-48", "Informe quantas unidades têm defeito.");
        return (new(p.LojaId, p.Id, TipoMovimentoEstoque.Avaria, LocalEstoque.Disponivel, -quantidade, usuarioId, ocorrenciaId: ocorrenciaId),
                new(p.LojaId, p.Id, TipoMovimentoEstoque.Avaria, LocalEstoque.Avariado, quantidade, usuarioId, ocorrenciaId: ocorrenciaId));
    }

    /// <summary>RN-48/49: produto devolvido volta ao disponível ou vai para o avariado.</summary>
    public static MovimentoEstoque Retorno(Ocorrencia o, Guid produtoId, int quantidade, bool comDefeito, Guid usuarioId) =>
        new(o.LojaId, produtoId, o.Tipo == TipoOcorrencia.Devolucao ? TipoMovimentoEstoque.Devolucao : TipoMovimentoEstoque.Troca,
            comDefeito ? LocalEstoque.Avariado : LocalEstoque.Disponivel, quantidade, usuarioId, ocorrenciaId: o.Id);

    /// <summary>Na troca, o produto novo sai do disponível.</summary>
    public static MovimentoEstoque SaidaPorTroca(Ocorrencia o, Guid produtoId, int quantidade, Guid usuarioId) =>
        new(o.LojaId, produtoId, TipoMovimentoEstoque.Troca, LocalEstoque.Disponivel, -quantidade, usuarioId, ocorrenciaId: o.Id);
}
