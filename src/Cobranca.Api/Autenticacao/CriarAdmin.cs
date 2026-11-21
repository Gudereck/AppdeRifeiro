using System.Security.Cryptography;
using System.Text;

namespace Cobranca.Api.Autenticacao;

/// <summary>
/// Comando de terminal: dotnet run --project src/Cobranca.Api -- criar-admin
/// Pergunta o e-mail e a senha do administrador (a senha não aparece na tela) e grava no .env
/// só o hash da senha. Também cria a JWT_CHAVE se ela ainda não existir.
/// </summary>
public static class CriarAdmin
{
    public static int Executar()
    {
        var arquivo = AcharEnv();
        if (arquivo is null)
        {
            Console.Error.WriteLine("Não achei o .env. Copie .env.example para .env na raiz do projeto e rode de novo.");
            return 1;
        }

        Console.WriteLine($"Configurando o administrador em {arquivo}");
        Console.Write("E-mail: ");
        var email = (Console.ReadLine() ?? "").Trim().ToLowerInvariant();
        if (!email.Contains('@') || email.Contains(' '))
        {
            Console.Error.WriteLine("E-mail inválido.");
            return 1;
        }

        var senha = LerSenha("Senha (mínimo 8 caracteres): ");
        if (senha.Length < 8)
        {
            Console.Error.WriteLine("A senha precisa ter pelo menos 8 caracteres.");
            return 1;
        }
        if (LerSenha("Repita a senha: ") != senha)
        {
            Console.Error.WriteLine("As senhas não conferem.");
            return 1;
        }

        var linhas = File.Exists(arquivo) ? File.ReadAllLines(arquivo).ToList() : [];
        var criouChave = false;
        if (!linhas.Any(l => l.StartsWith("JWT_CHAVE=")))
        {
            Definir(linhas, "JWT_CHAVE", Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
            criouChave = true;
        }
        Definir(linhas, "ADMIN_EMAIL", email);
        // O hash do ASP.NET Identity é base64 (sem espaços nem aspas), seguro para o .env.
        Definir(linhas, "ADMIN_SENHA_HASH", Senhas.GerarHash(senha));
        File.WriteAllLines(arquivo, linhas, new UTF8Encoding(false));

        Console.WriteLine();
        Console.WriteLine($"Pronto: administrador {email} gravado no .env{(criouChave ? " (e JWT_CHAVE criada)" : "")}.");
        Console.WriteLine("Reinicie a API para valer.");
        return 0;
    }

    private static void Definir(List<string> linhas, string nome, string valor)
    {
        var i = linhas.FindIndex(l => l.StartsWith(nome + "="));
        if (i >= 0)
        {
            linhas[i] = $"{nome}={valor}";
            return;
        }
        if (!linhas.Any(l => l.StartsWith("# Login")))
        {
            if (linhas.Count > 0 && linhas[^1].Length > 0) linhas.Add("");
            linhas.Add("# Login (gerado por: dotnet run --project src/Cobranca.Api -- criar-admin)");
        }
        linhas.Add($"{nome}={valor}");
    }

    /// <summary>Procura o .env subindo as pastas, como o Program.cs faz ao carregar.</summary>
    private static string? AcharEnv()
    {
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
        {
            var env = Path.Combine(dir.FullName, ".env");
            if (File.Exists(env)) return env;
        }
        return null;
    }

    private static string LerSenha(string pergunta)
    {
        Console.Write(pergunta);
        if (Console.IsInputRedirected)
        {
            var linha = Console.ReadLine() ?? "";
            Console.WriteLine();
            return linha;
        }
        var sb = new StringBuilder();
        while (true)
        {
            var k = Console.ReadKey(intercept: true);
            if (k.Key == ConsoleKey.Enter) break;
            if (k.Key == ConsoleKey.Backspace)
            {
                if (sb.Length > 0)
                {
                    sb.Length--;
                    Console.Write("\b \b");
                }
                continue;
            }
            if (!char.IsControl(k.KeyChar))
            {
                sb.Append(k.KeyChar);
                Console.Write('*');
            }
        }
        Console.WriteLine();
        return sb.ToString();
    }
}
