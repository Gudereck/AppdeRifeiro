using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>
/// A loja é o cliente do sistema (seção 1). Não tem LojaId: ela é a raiz.
/// A situação da assinatura NÃO fica aqui (seria dado derivado): veja <see cref="Assinatura"/>.
/// </summary>
public class Loja
{
    public const decimal MultaMaxima = 2m; // RN-30 (CDC)

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string NomeFantasia { get; private set; } = "";
    /// <summary>CNPJ ou CPF, só dígitos.</summary>
    public string Documento { get; private set; } = "";
    public string? Telefone { get; private set; }
    public string Cidade { get; private set; } = "";
    public string UF { get; private set; } = "";
    public DateTime CriadaEm { get; private set; }

    // RN-29 a RN-31: multa e juros vêm desligados.
    public bool MultaEJurosAtivos { get; private set; }
    public decimal PercentualMulta { get; private set; }
    public decimal PercentualJurosMensal { get; private set; }

    /// <summary>RN-36: tempo padrão de cada visita na rota.</summary>
    public int MinutosPorVisita { get; private set; } = 10;

    /// <summary>Chave PIX da loja: usada no QR Code quando o vendedor não tem chave própria.</summary>
    public string? ChavePix { get; private set; }

    public void DefinirChavePix(string? chave) => ChavePix = string.IsNullOrWhiteSpace(chave) ? null : chave.Trim();

    private Loja() { }

    public Loja(string nomeFantasia, string documento, string cidade, string uf, DateTime criadaEm)
    {
        if (string.IsNullOrWhiteSpace(nomeFantasia))
            throw new RegraDeNegocioException("RN-01", "O nome da loja é obrigatório.");
        NomeFantasia = nomeFantasia.Trim();
        Documento = new string(documento.Where(char.IsDigit).ToArray());
        Cidade = cidade.Trim();
        UF = uf.Trim().ToUpperInvariant();
        CriadaEm = criadaEm;
    }

    public void ConfigurarMultaEJuros(bool ativos, decimal percentualMulta, decimal percentualJurosMensal)
    {
        if (percentualMulta < 0 || percentualMulta > MultaMaxima)
            throw new RegraDeNegocioException("RN-30", $"A multa vai de 0 a {MultaMaxima}%.");
        if (percentualJurosMensal < 0)
            throw new RegraDeNegocioException("RN-31", "Os juros não podem ser negativos.");
        MultaEJurosAtivos = ativos;
        PercentualMulta = percentualMulta;
        PercentualJurosMensal = percentualJurosMensal;
    }

    public void DefinirMinutosPorVisita(int minutos)
    {
        if (minutos < 1) throw new RegraDeNegocioException("RN-36", "O tempo de visita deve ser positivo.");
        MinutosPorVisita = minutos;
    }
}
