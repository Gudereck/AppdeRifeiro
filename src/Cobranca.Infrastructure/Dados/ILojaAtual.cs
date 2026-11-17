namespace Cobranca.Infrastructure.Dados;

/// <summary>Loja do usuário logado. Vai vir do token de login; por enquanto a API lê de um header.</summary>
public interface ILojaAtual
{
    Guid LojaId { get; }
}
