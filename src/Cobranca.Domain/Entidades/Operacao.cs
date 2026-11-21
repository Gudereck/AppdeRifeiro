using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>Categoria de despesa (combustível, almoço…), personalizável por loja.</summary>
public class CategoriaDespesa : EntidadeDaLoja
{
    public string Nome { get; private set; } = "";

    private CategoriaDespesa() { }

    public CategoriaDespesa(Guid lojaId, string nome)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome), "RN-01", "O nome da categoria é obrigatório.");
        LojaId = lojaId;
        Nome = nome.Trim();
    }
}

/// <summary>Gasto do vendedor na rua, descontado no fechamento do período.</summary>
public class Despesa : EntidadeDaLoja
{
    public Guid UsuarioId { get; private set; }
    public Guid CategoriaId { get; private set; }
    public decimal Valor { get; private set; }
    public DateOnly Data { get; private set; }
    public string? Descricao { get; private set; }
    public string? FotoComprovanteUrl { get; private set; }

    private Despesa() { }

    public Despesa(Usuario usuario, CategoriaDespesa categoria, decimal valor, DateOnly data, string? descricao = null, string? fotoUrl = null)
    {
        ExigirMesmaLoja(usuario.LojaId, categoria, "RN-02");
        Exigir(valor > 0, "RN-21", "A despesa deve ser maior que zero.");
        Exigir(decimal.Round(valor, 2) == valor, "RN-21", "O valor tem no máximo 2 casas decimais.");
        LojaId = usuario.LojaId;
        UsuarioId = usuario.Id;
        CategoriaId = categoria.Id;
        Valor = valor;
        Data = data;
        Descricao = descricao?.Trim();
        FotoComprovanteUrl = fotoUrl;
    }
}

/// <summary>
/// Fechamento do período de um vendedor (a "conferência" do mercado): o dono confere vendas, acertos,
/// pagamentos e despesas do período e fecha. Depois disso, nada daquele período pode ser alterado.
/// Os totais do fechamento são calculados dos lançamentos (que ficam travados), não gravados.
/// </summary>
public class Fechamento : EntidadeDaLoja
{
    public Guid VendedorId { get; private set; }
    public DateOnly Inicio { get; private set; }
    public DateOnly Fim { get; private set; }
    public DateTime FechadoEm { get; private set; }
    public Guid FechadoPorId { get; private set; }

    private Fechamento() { }

    public Fechamento(Usuario vendedor, DateOnly inicio, DateOnly fim, DateTime fechadoEm, Guid fechadoPorId,
        IEnumerable<Fechamento> anterioresDoVendedor)
    {
        Exigir(fim >= inicio, "RN-01", "O fim do período deve ser depois do início.");
        Exigir(anterioresDoVendedor.All(f => f.Fim < inicio || f.Inicio > fim), "RN-01", "Este período já foi fechado.");
        LojaId = vendedor.LojaId;
        VendedorId = vendedor.Id;
        Inicio = inicio;
        Fim = fim;
        FechadoEm = fechadoEm;
        FechadoPorId = fechadoPorId;
    }

    public bool Cobre(Guid vendedorId, DateOnly data) => vendedorId == VendedorId && data >= Inicio && data <= Fim;

    /// <summary>Lançamento em período fechado não pode ser criado, alterado nem apagado.</summary>
    public static void ExigirAberto(IEnumerable<Fechamento> fechamentos, Guid vendedorId, DateOnly data)
    {
        if (fechamentos.Any(f => f.Cobre(vendedorId, data)))
            throw new RegraDeNegocioException("RN-01", "Este período já foi fechado e não pode ser alterado.");
    }
}

/// <summary>Agenda do vendedor: lembrete livre ou ligado a um cliente/parcela (próxima tentativa de cobrança).</summary>
public class Lembrete : EntidadeDaLoja
{
    public Guid UsuarioId { get; private set; }
    public Guid? ClienteId { get; private set; }
    public Guid? ParcelaId { get; private set; }
    public DateTime Quando { get; private set; }
    public string Texto { get; private set; } = "";
    public DateTime? ConcluidoEm { get; private set; }

    private Lembrete() { }

    public Lembrete(Usuario usuario, DateTime quando, string texto, Cliente? cliente = null, Parcela? parcela = null)
    {
        Exigir(!string.IsNullOrWhiteSpace(texto), "RN-01", "Escreva o lembrete.");
        if (cliente is not null) ExigirMesmaLoja(usuario.LojaId, cliente, "RN-02");
        LojaId = usuario.LojaId;
        UsuarioId = usuario.Id;
        Quando = quando;
        Texto = texto.Trim();
        ClienteId = cliente?.Id;
        ParcelaId = parcela?.Id;
    }

    public void Concluir(DateTime quando) => ConcluidoEm ??= quando;
}

/// <summary>
/// Check-in numa visita: prova que o vendedor esteve no cliente, com local e resultado,
/// mesmo quando não houve pagamento (ausente, pediu prazo, recusou).
/// </summary>
public class Visita : EntidadeDaLoja
{
    public Guid VendedorId { get; private set; }
    public Guid ClienteId { get; private set; }
    public Guid? ParadaRotaId { get; private set; }
    public DateTime RealizadaEm { get; private set; }
    public double? Latitude { get; private set; }
    public double? Longitude { get; private set; }
    public ResultadoVisita Resultado { get; private set; }
    public string? Observacao { get; private set; }
    /// <summary>Quando o cliente pede para voltar outro dia.</summary>
    public DateOnly? VoltarEm { get; private set; }

    private Visita() { }

    public Visita(Usuario vendedor, Cliente cliente, DateTime realizadaEm, ResultadoVisita resultado,
        double? latitude = null, double? longitude = null, string? observacao = null, DateOnly? voltarEm = null, ParadaRota? parada = null)
    {
        ExigirMesmaLoja(vendedor.LojaId, cliente, "RN-02");
        Exigir(latitude.HasValue == longitude.HasValue, "RN-15", "Informe latitude e longitude juntas.");
        Exigir(resultado != ResultadoVisita.PediuPrazo || voltarEm.HasValue, "RN-33", "Informe quando voltar.");
        LojaId = vendedor.LojaId;
        VendedorId = vendedor.Id;
        ClienteId = cliente.Id;
        ParadaRotaId = parada?.Id;
        RealizadaEm = realizadaEm;
        Latitude = latitude;
        Longitude = longitude;
        Resultado = resultado;
        Observacao = observacao?.Trim();
        VoltarEm = voltarEm;
    }
}
