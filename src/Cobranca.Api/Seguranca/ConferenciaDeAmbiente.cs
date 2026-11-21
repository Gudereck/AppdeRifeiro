using System.Text;
using Npgsql;

namespace Cobranca.Api.Seguranca;

/// <summary>
/// Confere as variáveis de ambiente ao subir a API.
/// Em produção, um problema impede a API de subir (melhor parar do que rodar inseguro);
/// em desenvolvimento, só avisa no log.
/// </summary>
public static class ConferenciaDeAmbiente
{
    /// <summary>Valores que já apareceram no repositório: nunca valem em produção.</summary>
    private static readonly string[] SenhasConhecidas =
        ["troque_esta_senha", "cobranca_dev", "cobranca", "postgres", "123456", "senha", "password"];

    public static void Conferir(IConfiguration config, IHostEnvironment ambiente, ILogger log)
    {
        var problemas = new List<string>();

        var conexao = config.GetConnectionString("Cobranca");
        if (string.IsNullOrWhiteSpace(conexao))
            problemas.Add("Falta ConnectionStrings__Cobranca.");
        else
        {
            var senhaBanco = new NpgsqlConnectionStringBuilder(conexao).Password ?? "";
            if (senhaBanco.Length < 12 || SenhasConhecidas.Contains(senhaBanco, StringComparer.OrdinalIgnoreCase))
                problemas.Add("A senha do banco é fraca ou já apareceu no repositório. Use uma aleatória: openssl rand -hex 24");
        }

        var chave = config["JWT_CHAVE"] ?? "";
        if (Encoding.UTF8.GetByteCount(chave) < 32)
            problemas.Add("JWT_CHAVE está vazia ou curta (mínimo 32 caracteres). Gere com: openssl rand -hex 32");

        var adminEmail = config["ADMIN_EMAIL"];
        var adminHash = config["ADMIN_SENHA_HASH"];
        if (string.IsNullOrWhiteSpace(adminEmail) != string.IsNullOrWhiteSpace(adminHash))
            problemas.Add("ADMIN_EMAIL e ADMIN_SENHA_HASH precisam estar os dois preenchidos (ou os dois vazios). Use o comando criar-admin.");
        else if (!string.IsNullOrWhiteSpace(adminHash) && !HashValido(adminHash))
            problemas.Add("ADMIN_SENHA_HASH não é um hash válido. Gere com o comando criar-admin (nunca coloque a senha em si).");
        else if (string.IsNullOrWhiteSpace(adminEmail))
            log.Configuracao("Administrador não configurado: ninguém entra como Admin. Rode o comando criar-admin.");

        if (!ambiente.IsDevelopment()
            && (config["LIMITE_LOGIN_POR_MINUTO"] is { Length: > 0 } || config["LIMITE_API_POR_MINUTO"] is { Length: > 0 }))
            log.Configuracao("Limites de requisições alterados por LIMITE_LOGIN_POR_MINUTO/LIMITE_API_POR_MINUTO. Isso é só para testes automáticos.");

        if (problemas.Count == 0) return;

        foreach (var p in problemas) log.Configuracao(p);
        if (!ambiente.IsDevelopment())
            throw new InvalidOperationException(
                "Configuração insegura, a API não vai subir:\n- " + string.Join("\n- ", problemas));
    }

    /// <summary>Hash do ASP.NET Identity v3: base64 que começa com o byte 0x01.</summary>
    private static bool HashValido(string hash)
    {
        try
        {
            var bytes = Convert.FromBase64String(hash.Trim());
            return bytes.Length >= 13 && bytes[0] == 0x01;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
