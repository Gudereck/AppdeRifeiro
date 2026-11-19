using Microsoft.Extensions.Caching.Memory;

namespace Cobranca.Api.Autenticacao;

/// <summary>
/// Depois de 5 senhas erradas para o mesmo e-mail em 15 minutos, o login desse e-mail fica
/// travado até a janela acabar, mesmo com a senha certa. Complementa o limite por IP
/// (quem troca de IP continua barrado pelo e-mail).
/// Conta também e-mails que não existem, para não revelar quais estão cadastrados.
/// Fica na memória da API: reiniciar a API zera as contagens.
/// </summary>
public class BloqueioDeLogin(IMemoryCache cache)
{
    public const int MaximoDeFalhas = 5;
    public static readonly TimeSpan Janela = TimeSpan.FromMinutes(15);

    private sealed class Contador { public int Falhas; }

    private static string Chave(string email) => "login-falhas:" + email;

    public bool EstaBloqueado(string email) =>
        cache.TryGetValue(Chave(email), out Contador? c) && Volatile.Read(ref c!.Falhas) >= MaximoDeFalhas;

    /// <summary>Devolve quantas falhas o e-mail tem na janela atual.</summary>
    public int RegistrarFalha(string email)
    {
        var contador = cache.GetOrCreate(Chave(email), e =>
        {
            e.AbsoluteExpirationRelativeToNow = Janela;
            return new Contador();
        })!;
        return Interlocked.Increment(ref contador.Falhas);
    }

    public void Limpar(string email) => cache.Remove(Chave(email));
}
