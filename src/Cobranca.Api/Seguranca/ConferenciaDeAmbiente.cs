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

    private const string ChaveDeExemplo = "troque_por_uma_chave_aleatoria_de_32_ou_mais_caracteres";

    public const int TamanhoMinimoSenhaAdmin = 10;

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

        var chave = config["Jwt:Chave"] ?? "";
        if (Encoding.UTF8.GetByteCount(chave) < 32 || chave == ChaveDeExemplo)
            problemas.Add("Jwt__Chave está vazia, curta ou é a do exemplo. Gere com: openssl rand -hex 32");

        var senhaAdmin = config["Admin:Senha"];
        if (!string.IsNullOrEmpty(senhaAdmin) && senhaAdmin.Length < TamanhoMinimoSenhaAdmin)
            problemas.Add($"Admin__Senha precisa de pelo menos {TamanhoMinimoSenhaAdmin} caracteres.");

        if (config.GetValue<bool>("SEMEAR_DEMO") && ambiente.IsProduction())
            log.Configuracao("SEMEAR_DEMO=true em produção: as contas de demonstração (senha 123456, inclusive um administrador) estão ativas. Desligue antes de ter clientes de verdade.");

        if (problemas.Count == 0) return;

        foreach (var p in problemas) log.Configuracao(p);
        if (!ambiente.IsDevelopment())
            throw new InvalidOperationException(
                "Configuração insegura, a API não vai subir:\n- " + string.Join("\n- ", problemas));
    }
}
