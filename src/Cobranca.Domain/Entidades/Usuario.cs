using Cobranca.Domain.Comum;

namespace Cobranca.Domain.Entidades;

/// <summary>Seção 2: dono ou vendedor de uma loja.</summary>
public class Usuario : EntidadeDaLoja
{
    public string Nome { get; private set; } = "";
    /// <summary>Único no sistema todo: o login é só e-mail e senha, sem escolher loja.</summary>
    public string Email { get; private set; } = "";
    /// <summary>RN-06: só o hash, nunca a senha.</summary>
    public string SenhaHash { get; private set; } = "";
    public PerfilUsuario Perfil { get; private set; }
    /// <summary>RN-07: desativado não loga, mas o histórico fica.</summary>
    public bool Ativo { get; private set; } = true;

    // RN-35: ponto de partida e expediente para a rota.
    public TimeOnly InicioExpediente { get; private set; } = new(8, 0);
    public TimeOnly FimExpediente { get; private set; } = new(18, 0);
    public double? PartidaLatitude { get; private set; }
    public double? PartidaLongitude { get; private set; }
    public string? PartidaEndereco { get; private set; }
    /// <summary>Chave PIX própria do vendedor (opcional). Sem ela, vale a da loja.</summary>
    public string? ChavePix { get; private set; }

    public void DefinirChavePix(string? chave) => ChavePix = string.IsNullOrWhiteSpace(chave) ? null : chave.Trim();

    private Usuario() { }

    public Usuario(Guid lojaId, string nome, string email, string senhaHash, PerfilUsuario perfil)
    {
        LojaId = lojaId;
        Nome = nome.Trim();
        Email = email.Trim().ToLowerInvariant();
        SenhaHash = senhaHash;
        Perfil = perfil;
    }

    public void DefinirExpediente(TimeOnly inicio, TimeOnly fim)
    {
        Exigir(fim > inicio, "RN-35", "O fim do expediente deve ser depois do início.");
        InicioExpediente = inicio;
        FimExpediente = fim;
    }

    public void DefinirPartida(double latitude, double longitude, string? descricao)
    {
        PartidaLatitude = latitude;
        PartidaLongitude = longitude;
        PartidaEndereco = descricao;
    }

    /// <summary>Corrigir nome ou e-mail (o e-mail é o login; quem chama confere que ele não está em uso).</summary>
    public void AlterarIdentificacao(string nome, string email)
    {
        Exigir(!string.IsNullOrWhiteSpace(nome), "RN-06", "O nome é obrigatório.");
        Exigir(email.Contains('@'), "RN-06", "Informe um e-mail válido.");
        Nome = nome.Trim();
        Email = email.Trim().ToLowerInvariant();
    }

    /// <summary>RN-06: recebe o hash da senha nova, nunca a senha.</summary>
    public void AlterarSenha(string senhaHash)
    {
        Exigir(!string.IsNullOrWhiteSpace(senhaHash), "RN-06", "A senha é obrigatória.");
        SenhaHash = senhaHash;
    }

    public void Desativar() => Ativo = false;
    public void Reativar() => Ativo = true;
}
