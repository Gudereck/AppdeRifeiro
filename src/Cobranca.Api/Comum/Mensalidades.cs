using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

/// <summary>Cria as mensalidades que faltam em todas as assinaturas abertas (RN-03).</summary>
public static class Mensalidades
{
    public static async Task<int> GerarAsync(CobrancaDbContext db, DateOnly hoje, CancellationToken ct)
    {
        var abertas = await db.Assinaturas.Include(a => a.Mensalidades).Where(a => a.CanceladaEm == null).ToListAsync(ct);
        if (abertas.Count == 0) return 0;
        var valores = await db.Planos.ToDictionaryAsync(p => p.Id, p => p.ValorMensal, ct);

        var total = 0;
        foreach (var assinatura in abertas)
        {
            foreach (var m in assinatura.GerarMensalidadesAte(hoje, valores.GetValueOrDefault(assinatura.PlanoId)))
            {
                // Plano grátis: a mensalidade já nasce paga, para a loja nunca ficar "atrasada" por R$ 0,00.
                if (m.Valor == 0) m.RegistrarPagamento(m.Competencia);
                db.Mensalidades.Add(m);
                total++;
            }
        }
        if (total > 0) await db.SaveChangesAsync(ct);
        return total;
    }
}

/// <summary>Roda ao subir a API e depois a cada 6 horas: a mensalidade do mês aparece no dia 1º.</summary>
public class GeradorDeMensalidades(IServiceScopeFactory escopos, Relogio relogio, ILogger<GeradorDeMensalidades> log) : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var escopo = escopos.CreateScope();
                var db = escopo.ServiceProvider.GetRequiredService<CobrancaDbContext>();
                var novas = await Mensalidades.GerarAsync(db, relogio.Hoje, ct);
                if (novas > 0) log.LogInformation("{Quantidade} mensalidade(s) gerada(s).", novas);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogError(e, "Falha ao gerar as mensalidades; tenta de novo em {Intervalo}.", Intervalo);
            }
            try { await Task.Delay(Intervalo, ct); } catch (OperationCanceledException) { break; }
        }
    }
}
