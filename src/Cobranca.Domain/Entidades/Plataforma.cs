using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>Plano vendido para as lojas (ex.: "Padrão", R$ 149,90/mês).</summary>
public class Plano
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Nome { get; private set; } = "";
    public decimal ValorMensal { get; private set; }
    public bool Ativo { get; private set; } = true;

    private Plano() { }

    public Plano(string nome, decimal valorMensal)
    {
        if (valorMensal < 0) throw new RegraDeNegocioException("RN-03", "O valor do plano não pode ser negativo.");
        Nome = nome.Trim();
        ValorMensal = valorMensal;
    }
}

/// <summary>
/// Contrato da loja com o sistema. Uma loja tem no máximo uma assinatura aberta (sem CanceladaEm).
/// A situação (RN-03) é calculada, nunca gravada.
/// </summary>
public class Assinatura
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid LojaId { get; private set; }
    public Guid PlanoId { get; private set; }
    public DateOnly Inicio { get; private set; }
    public DateOnly FimTeste { get; private set; }
    /// <summary>Dia do mês em que a mensalidade vence (1 a 28, existe em todo mês).</summary>
    public int DiaVencimento { get; private set; }
    public DateTime? CanceladaEm { get; private set; }
    /// <summary>Depois de uma reativação: a cobrança recomeça neste mês (os meses cancelados não são cobrados).</summary>
    public DateOnly? CobrarAPartirDe { get; private set; }

    private readonly List<Mensalidade> _mensalidades = [];
    public IReadOnlyList<Mensalidade> Mensalidades => _mensalidades;

    private Assinatura() { }

    public Assinatura(Guid lojaId, Guid planoId, DateOnly inicio, int diasDeTeste, int diaVencimento)
    {
        if (diaVencimento is < 1 or > 28)
            throw new RegraDeNegocioException("RN-03", "O dia de vencimento vai de 1 a 28.");
        LojaId = lojaId;
        PlanoId = planoId;
        Inicio = inicio;
        FimTeste = inicio.AddDays(Math.Max(0, diasDeTeste));
        DiaVencimento = diaVencimento;
    }

    /// <summary>RN-03: Cancelada > EmTeste > Atrasada > Ativa.</summary>
    public SituacaoAssinatura Situacao(DateOnly hoje)
    {
        if (CanceladaEm.HasValue) return SituacaoAssinatura.Cancelada;
        if (hoje <= FimTeste) return SituacaoAssinatura.EmTeste;
        if (_mensalidades.Any(m => m.EstaAtrasada(hoje))) return SituacaoAssinatura.Atrasada;
        return SituacaoAssinatura.Ativa;
    }

    /// <summary>RN-04: atrasada ou cancelada não cria vendas.</summary>
    public static bool PermiteVendas(SituacaoAssinatura s) => s is SituacaoAssinatura.EmTeste or SituacaoAssinatura.Ativa;

    /// <summary>RN-05: cancelada não faz login.</summary>
    public static bool PermiteLogin(SituacaoAssinatura s) => s != SituacaoAssinatura.Cancelada;

    /// <summary>Gera a cobrança do mês. O valor é o do plano naquele momento (não muda depois).</summary>
    public Mensalidade GerarMensalidade(int ano, int mes, decimal valor)
    {
        var competencia = new DateOnly(ano, mes, 1);
        if (_mensalidades.Any(m => m.Competencia == competencia))
            throw new RegraDeNegocioException("RN-03", "A mensalidade deste mês já foi gerada.");
        var mensalidade = new Mensalidade(Id, competencia, new DateOnly(ano, mes, DiaVencimento), valor);
        _mensalidades.Add(mensalidade);
        return mensalidade;
    }

    public void Cancelar(DateTime quando) => CanceladaEm ??= quando;

    /// <summary>Volta a valer. As mensalidades do período cancelado não são geradas: a cobrança recomeça no mês de hoje.</summary>
    public void Reativar(DateOnly hoje)
    {
        if (CanceladaEm is null) return;
        CanceladaEm = null;
        CobrarAPartirDe = new DateOnly(hoje.Year, hoje.Month, 1);
    }

    /// <summary>Troca o plano; as mensalidades já geradas mantêm o valor que tinham.</summary>
    public void TrocarPlano(Guid planoId) => PlanoId = planoId;

    /// <summary>
    /// Gera as mensalidades que faltam, do primeiro vencimento depois do teste até o mês de hoje
    /// (a do mês aparece no dia 1º, antes de vencer). Cancelada não gera. Devolve as novas.
    /// </summary>
    public IReadOnlyList<Mensalidade> GerarMensalidadesAte(DateOnly hoje, decimal valor)
    {
        var novas = new List<Mensalidade>();
        if (CanceladaEm.HasValue) return novas;

        var mes = new DateOnly(FimTeste.Year, FimTeste.Month, 1);
        if (new DateOnly(mes.Year, mes.Month, DiaVencimento) <= FimTeste) mes = mes.AddMonths(1);
        if (CobrarAPartirDe is { } recomeco && recomeco > mes) mes = recomeco;
        var limite = new DateOnly(hoje.Year, hoje.Month, 1);
        var ultima = _mensalidades.Count > 0 ? _mensalidades.Max(m => m.Competencia) : (DateOnly?)null;
        if (ultima.HasValue && ultima.Value >= mes) mes = ultima.Value.AddMonths(1);

        for (; mes <= limite; mes = mes.AddMonths(1))
            novas.Add(GerarMensalidade(mes.Year, mes.Month, valor));
        return novas;
    }
}

/// <summary>Cobrança mensal da assinatura. Paga quando PagaEm tem valor.</summary>
public class Mensalidade
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid AssinaturaId { get; private set; }
    /// <summary>Primeiro dia do mês cobrado.</summary>
    public DateOnly Competencia { get; private set; }
    public DateOnly Vencimento { get; private set; }
    public decimal Valor { get; private set; }
    public DateOnly? PagaEm { get; private set; }

    private Mensalidade() { }

    internal Mensalidade(Guid assinaturaId, DateOnly competencia, DateOnly vencimento, decimal valor)
    {
        if (valor < 0) throw new RegraDeNegocioException("RN-03", "O valor da mensalidade não pode ser negativo.");
        AssinaturaId = assinaturaId;
        Competencia = competencia;
        Vencimento = vencimento;
        Valor = valor;
    }

    public bool EstaAtrasada(DateOnly hoje) => PagaEm is null && Vencimento < hoje;

    public void RegistrarPagamento(DateOnly data) => PagaEm ??= data;

    /// <summary>Desfaz um pagamento registrado por engano.</summary>
    public void DesfazerPagamento() => PagaEm = null;
}

/// <summary>Administrador do sistema (dono do RotaCred). Não pertence a nenhuma loja.</summary>
public class Administrador
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Nome { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string SenhaHash { get; private set; } = "";
    public bool Ativo { get; private set; } = true;

    private Administrador() { }

    public Administrador(string nome, string email, string senhaHash)
    {
        Nome = nome.Trim();
        Email = email.Trim().ToLowerInvariant();
        SenhaHash = senhaHash;
    }

    public void AlterarSenha(string senhaHash)
    {
        if (string.IsNullOrWhiteSpace(senhaHash)) throw new RegraDeNegocioException("RN-06", "A senha é obrigatória.");
        SenhaHash = senhaHash;
    }
}
