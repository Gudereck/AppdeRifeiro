using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>Seção 2: dono ou vendedor.</summary>
public class Usuario : EntidadeDaLoja
{
    public string Nome { get; private set; } = "";
    public string Email { get; private set; } = "";

    /// <summary>RN-06: só o hash, nunca a senha.</summary>
    public string SenhaHash { get; private set; } = "";

    public PerfilUsuario Perfil { get; private set; }

    /// <summary>RN-07: desativado não loga, mas o histórico fica.</summary>
    public bool Ativo { get; private set; } = true;

    // RN-35: ponto de partida e expediente para a rota.
    public double? PartidaLatitude { get; private set; }
    public double? PartidaLongitude { get; private set; }
    public TimeOnly InicioExpediente { get; private set; } = new(8, 0);
    public TimeOnly FimExpediente { get; private set; } = new(18, 0);

    private Usuario() { }

    public Usuario(Guid lojaId, string nome, string email, string senhaHash, PerfilUsuario perfil)
    {
        LojaId = lojaId;
        Nome = nome;
        Email = email.Trim().ToLowerInvariant();
        SenhaHash = senhaHash;
        Perfil = perfil;
    }

    public void Desativar() => Ativo = false;
}
