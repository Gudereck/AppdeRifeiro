using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>
/// Seção 9: troca, devolução ou defeito, ligada a um item da venda (RN-46).
/// TODO: recálculo das parcelas em aberto na troca por outro produto (RN-50) fica para a próxima etapa.
/// </summary>
public class Ocorrencia : EntidadeDaLoja
{
    public Guid ItemVendaId { get; private set; }
    public TipoOcorrencia Tipo { get; private set; }
    public int Quantidade { get; private set; }
    public bool ComDefeito { get; private set; }
    public string Motivo { get; private set; } = "";
    /// <summary>Só na troca por outro produto (ou outra cor/tamanho): a variação que o cliente levou.</summary>
    public Guid? VariacaoNovaId { get; private set; }
    /// <summary>Preço da variação nova no momento da troca (fato da troca, como o PrecoUnitario do item).</summary>
    public decimal? PrecoNovo { get; private set; }
    public AcertoOcorrencia Acerto { get; private set; }
    /// <summary>Valor acertado (abatido, estornado ou virado crédito). Zero quando não há dinheiro envolvido.</summary>
    public decimal Valor { get; private set; }
    public string? FotoUrl { get; private set; }
    public DateTime RegistradaEm { get; private set; }
    public Guid RegistradaPorId { get; private set; }

    private Ocorrencia() { }

    public Ocorrencia(ItemVenda item, TipoOcorrencia tipo, int quantidade, bool comDefeito, string motivo,
        DateTime registradaEm, Guid registradaPorId, AcertoOcorrencia acerto = AcertoOcorrencia.Nenhum, decimal valor = 0,
        Variacao? variacaoNova = null, string? fotoUrl = null)
    {
        Exigir(quantidade > 0, "RN-46", "Informe a quantidade.");
        Exigir(valor >= 0, "RN-51", "O valor do acerto não pode ser negativo.");
        Exigir((tipo == TipoOcorrencia.TrocaOutroProduto) == (variacaoNova is not null), "RN-50",
            "Informe o produto novo só na troca por outro produto.");
        if (variacaoNova is not null)
        {
            ExigirMesmaLoja(item.LojaId, variacaoNova, "RN-02");
            Exigir(variacaoNova.Id != item.VariacaoId, "RN-50", "O produto novo é igual ao trocado: use a troca pelo mesmo produto.");
        }

        LojaId = item.LojaId;
        ItemVendaId = item.Id;
        Tipo = tipo;
        Quantidade = quantidade;
        ComDefeito = comDefeito;
        Motivo = motivo.Trim();
        VariacaoNovaId = variacaoNova?.Id;
        PrecoNovo = variacaoNova?.Preco;
        Acerto = acerto;
        Valor = valor;
        FotoUrl = fotoUrl;
        RegistradaEm = registradaEm;
        RegistradaPorId = registradaPorId;
        item.Registrar(this);
    }

    /// <summary>RN-47: arrependimento em até 7 dias (venda fora do estabelecimento).</summary>
    public static bool DentroDoPrazoDeArrependimento(Venda venda, DateTime agora) => agora <= venda.CriadaEm.AddDays(7);
}

/// <summary>RN-52: crédito do cliente, usado como entrada numa próxima venda.</summary>
public class Credito : EntidadeDaLoja
{
    public Guid ClienteId { get; private set; }
    public Guid? OcorrenciaId { get; private set; }
    public decimal Valor { get; private set; }
    public Guid? UsadoNaVendaId { get; private set; }

    private Credito() { }

    public Credito(Cliente cliente, decimal valor, Ocorrencia? origem)
    {
        Exigir(valor > 0, "RN-52", "O crédito deve ser maior que zero.");
        LojaId = cliente.LojaId;
        ClienteId = cliente.Id;
        Valor = valor;
        OcorrenciaId = origem?.Id;
    }

    public bool Disponivel => UsadoNaVendaId is null;

    public void UsarNa(Venda venda)
    {
        Exigir(Disponivel, "RN-52", "Este crédito já foi usado.");
        Exigir(venda.ClienteId == ClienteId, "RN-52", "O crédito é de outro cliente.");
        UsadoNaVendaId = venda.Id;
    }
}
