namespace Cobranca.Domain.Entidades;

/// <summary>A loja é o cliente do sistema (seção 1). Não tem LojaId: ela é a raiz.</summary>
public class Loja
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Nome { get; private set; } = "";
    public StatusAssinatura StatusAssinatura { get; private set; } = StatusAssinatura.EmTeste;

    // RN-29 a RN-31: multa e juros vêm desligados.
    public bool MultaEJurosAtivos { get; private set; }
    public decimal PercentualMulta { get; private set; }
    public decimal PercentualJurosMensal { get; private set; }

    /// <summary>RN-36: tempo padrão de cada visita na rota.</summary>
    public int MinutosPorVisita { get; private set; } = 10;

    private Loja() { }

    public Loja(string nome)
    {
        Nome = nome;
    }

    /// <summary>RN-04: assinatura atrasada ou cancelada não cria vendas.</summary>
    public bool PodeCriarVendas =>
        StatusAssinatura is StatusAssinatura.EmTeste or StatusAssinatura.Ativa;

    /// <summary>RN-05</summary>
    public bool PermiteLogin => StatusAssinatura != StatusAssinatura.Cancelada;

    public void AlterarStatusAssinatura(StatusAssinatura status) => StatusAssinatura = status;
}
