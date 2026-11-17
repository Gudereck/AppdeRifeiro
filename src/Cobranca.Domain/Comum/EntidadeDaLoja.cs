namespace Cobranca.Domain.Comum;

/// <summary>
/// Base de todo registro que pertence a uma loja (RN-01).
/// O Id é um UUID, que pode ser gerado no celular (RN-40).
/// </summary>
public abstract class EntidadeDaLoja
{
    public Guid Id { get; protected set; } = Guid.NewGuid();
    public Guid LojaId { get; protected set; }
}
