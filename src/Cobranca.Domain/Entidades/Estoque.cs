using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>
/// Lugar onde a mercadoria fica: o depósito, o estoque de cada vendedor (o que vai no carro)
/// ou a área de avariados. O saldo de cada produto em cada local é a soma dos movimentos.
/// </summary>
public class LocalEstoque : EntidadeDaLoja
{
    public string Nome { get; private set; } = "";
    public TipoLocalEstoque Tipo { get; private set; }
    /// <summary>Só no tipo Vendedor: quem leva essa mercadoria.</summary>
    public Guid? ResponsavelId { get; private set; }
    public bool Ativo { get; private set; } = true;

    private LocalEstoque() { }

    private LocalEstoque(Guid lojaId, string nome, TipoLocalEstoque tipo, Guid? responsavelId)
    {
        LojaId = lojaId;
        Nome = nome.Trim();
        Tipo = tipo;
        ResponsavelId = responsavelId;
    }

    public static LocalEstoque Deposito(Guid lojaId, string nome = "Depósito") => new(lojaId, nome, TipoLocalEstoque.Deposito, null);
    public static LocalEstoque Avariados(Guid lojaId) => new(lojaId, "Avariados", TipoLocalEstoque.Avariados, null);

    public static LocalEstoque DoVendedor(Usuario vendedor)
    {
        Exigir(vendedor.Perfil == PerfilUsuario.Vendedor, "RN-11", "Só vendedor tem estoque próprio.");
        return new(vendedor.LojaId, $"Estoque de {vendedor.Nome}", TipoLocalEstoque.Vendedor, vendedor.Id);
    }

    public void Desativar() => Ativo = false;
}

/// <summary>Transferência de mercadoria entre locais (ex.: depósito → carro do vendedor).</summary>
public class Transferencia : EntidadeDaLoja
{
    public Guid OrigemId { get; private set; }
    public Guid DestinoId { get; private set; }
    public DateTime RealizadaEm { get; private set; }
    public Guid RealizadaPorId { get; private set; }

    private Transferencia() { }

    public Transferencia(LocalEstoque origem, LocalEstoque destino, DateTime realizadaEm, Guid realizadaPorId)
    {
        ExigirMesmaLoja(origem.LojaId, destino, "RN-02");
        Exigir(origem.Id != destino.Id, "RN-11", "Origem e destino devem ser diferentes.");
        LojaId = origem.LojaId;
        OrigemId = origem.Id;
        DestinoId = destino.Id;
        RealizadaEm = realizadaEm;
        RealizadaPorId = realizadaPorId;
    }

    /// <summary>Um par de movimentos por variação: sai da origem, entra no destino.</summary>
    public (MovimentoEstoque saida, MovimentoEstoque entrada) Mover(Variacao variacao, int quantidade)
    {
        Exigir(quantidade > 0, "RN-11", "Informe a quantidade a transferir.");
        ExigirMesmaLoja(LojaId, variacao, "RN-02");
        return (MovimentoEstoque.Criar(LojaId, variacao.Id, OrigemId, TipoMovimentoEstoque.Transferencia, -quantidade, RealizadaPorId, transferenciaId: Id),
                MovimentoEstoque.Criar(LojaId, variacao.Id, DestinoId, TipoMovimentoEstoque.Transferencia, quantidade, RealizadaPorId, transferenciaId: Id));
    }
}

/// <summary>
/// Cada entrada ou saída física de mercadoria num local. O estoque é a soma destes movimentos,
/// o que também dá o histórico de onde cada unidade foi parar. Positivo entra, negativo sai.
/// Tem no máximo uma origem (item de venda, acerto, ocorrência ou transferência).
/// </summary>
public class MovimentoEstoque : EntidadeDaLoja
{
    /// <summary>O estoque é por variação (cor/tamanho), não por produto.</summary>
    public Guid VariacaoId { get; private set; }
    public Guid LocalId { get; private set; }
    public TipoMovimentoEstoque Tipo { get; private set; }
    public int Quantidade { get; private set; }
    public Guid UsuarioId { get; private set; }
    public Guid? ItemVendaId { get; private set; }
    public Guid? AcertoId { get; private set; }
    public Guid? OcorrenciaId { get; private set; }
    public Guid? TransferenciaId { get; private set; }

    private MovimentoEstoque() { }

    internal static MovimentoEstoque Criar(Guid lojaId, Guid variacaoId, Guid localId, TipoMovimentoEstoque tipo, int quantidade,
        Guid usuarioId, Guid? itemVendaId = null, Guid? acertoId = null, Guid? ocorrenciaId = null, Guid? transferenciaId = null)
    {
        Exigir(quantidade != 0, "RN-11", "O movimento precisa ter quantidade.");
        return new MovimentoEstoque
        {
            LojaId = lojaId, VariacaoId = variacaoId, LocalId = localId, Tipo = tipo, Quantidade = quantidade, UsuarioId = usuarioId,
            ItemVendaId = itemVendaId, AcertoId = acertoId, OcorrenciaId = ocorrenciaId, TransferenciaId = transferenciaId,
        };
    }

    /// <summary>Mercadoria nova chegando (compra do fornecedor).</summary>
    public static MovimentoEstoque Entrada(Variacao p, LocalEstoque local, int quantidade, Guid usuarioId)
    {
        Exigir(quantidade > 0, "RN-11", "A entrada deve ser positiva.");
        ExigirMesmaLoja(p.LojaId, local, "RN-02");
        return Criar(p.LojaId, p.Id, local.Id, TipoMovimentoEstoque.Entrada, quantidade, usuarioId);
    }

    /// <summary>Correção depois de contar o estoque.</summary>
    public static MovimentoEstoque Ajuste(Variacao p, LocalEstoque local, int diferenca, Guid usuarioId)
    {
        ExigirMesmaLoja(p.LojaId, local, "RN-02");
        return Criar(p.LojaId, p.Id, local.Id, TipoMovimentoEstoque.Ajuste, diferenca, usuarioId);
    }

    /// <summary>RN-48: unidades com defeito saem do local e vão para os avariados.</summary>
    public static (MovimentoEstoque saida, MovimentoEstoque entrada) Avaria(Variacao p, LocalEstoque origem, LocalEstoque avariados,
        int quantidade, Guid usuarioId, Guid? ocorrenciaId = null)
    {
        Exigir(quantidade > 0, "RN-48", "Informe quantas unidades têm defeito.");
        Exigir(avariados.Tipo == TipoLocalEstoque.Avariados, "RN-48", "O destino deve ser o local de avariados.");
        return (Criar(p.LojaId, p.Id, origem.Id, TipoMovimentoEstoque.Avaria, -quantidade, usuarioId, ocorrenciaId: ocorrenciaId),
                Criar(p.LojaId, p.Id, avariados.Id, TipoMovimentoEstoque.Avaria, quantidade, usuarioId, ocorrenciaId: ocorrenciaId));
    }

    /// <summary>RN-48/49: produto devolvido numa ocorrência volta a um local (avariados, se tiver defeito).</summary>
    public static MovimentoEstoque Retorno(Ocorrencia o, Guid variacaoId, int quantidade, LocalEstoque destino, Guid usuarioId) =>
        Criar(o.LojaId, variacaoId, destino.Id,
            o.Tipo == TipoOcorrencia.Devolucao ? TipoMovimentoEstoque.Devolucao : TipoMovimentoEstoque.Troca,
            quantidade, usuarioId, ocorrenciaId: o.Id);

    /// <summary>Na troca, o produto novo sai do local do vendedor.</summary>
    public static MovimentoEstoque SaidaPorTroca(Ocorrencia o, Guid variacaoId, int quantidade, LocalEstoque origem, Guid usuarioId) =>
        Criar(o.LojaId, variacaoId, origem.Id, TipoMovimentoEstoque.Troca, -quantidade, usuarioId, ocorrenciaId: o.Id);
}
