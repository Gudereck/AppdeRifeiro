namespace Cobranca.Domain.Comum;

/// <summary>
/// Base de todo registro que pertence a uma loja (RN-01).
/// O Id é um UUID, que pode ser gerado no celular (RN-40).
/// CriadoEm e AtualizadoEm são preenchidos pelo banco ao salvar (usados na sincronização, RN-44).
/// </summary>
public abstract class EntidadeDaLoja
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();
    public Guid LojaId { get; protected set; }
    public DateTime CriadoEm { get; private set; }
    public DateTime AtualizadoEm { get; private set; }

    protected static void Exigir(bool condicao, string regra, string mensagem)
    {
        if (!condicao) throw new RegraDeNegocioException(regra, mensagem);
    }

    protected static void ExigirMesmaLoja(Guid lojaId, EntidadeDaLoja outra, string regra)
    {
        if (outra.LojaId != lojaId)
            throw new RegraDeNegocioException(regra, "Registro de outra loja.");
    }
}
