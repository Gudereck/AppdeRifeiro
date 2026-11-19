using Cobranca.Api.Autenticacao;
using Cobranca.Api.Comum;
using Cobranca.Api.Seguranca;
using Cobranca.Domain;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Dados;

/// <summary>
/// Cadastros iniciais, feitos ao subir a API. Os dois só criam o que ainda não existe
/// (nunca alteram nem trocam senha de quem já está no banco).
/// </summary>
public static class Semeador
{
    /// <summary>
    /// Administrador do sistema a partir de Admin__Email e Admin__Senha.
    /// É assim que o primeiro administrador de produção é criado.
    /// </summary>
    public static async Task CriarAdministrador(CobrancaDbContext db, IConfiguration config, ILogger log)
    {
        var email = config["Admin:Email"]?.Trim().ToLowerInvariant();
        var senha = config["Admin:Senha"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(senha)) return;
        if (await db.Administradores.AnyAsync(a => a.Email == email)) return;

        if (senha.Length < ConferenciaDeAmbiente.TamanhoMinimoSenhaAdmin)
            throw new InvalidOperationException($"Admin__Senha precisa de pelo menos {ConferenciaDeAmbiente.TamanhoMinimoSenhaAdmin} caracteres.");

        db.Administradores.Add(new Administrador(config["Admin:Nome"] ?? "Administrador", email, Senhas.Hash(senha)));
        await db.SaveChangesAsync();
        log.LogInformation("Administrador {Email} criado.", email);
    }

    public const string SenhaDemo = "123456";

    /// <summary>
    /// Lojas e contas de demonstração (as mesmas da tela de login), todas com a senha 123456.
    /// Ligado por SEMEAR_DEMO=true. Não use num sistema com clientes de verdade.
    /// </summary>
    public static async Task CriarDemonstracao(CobrancaDbContext db, TimeProvider relogio, ILogger log)
    {
        const string docLojaPrincipal = "11111111000101";
        if (await db.Lojas.AnyAsync(l => l.Documento == docLojaPrincipal)) return;

        var hoje = relogio.Hoje();
        var agora = relogio.GetUtcNow().UtcDateTime;
        var hash = Senhas.Hash(SenhaDemo); // um hash só: as contas de demonstração têm a mesma senha

        if (!await db.Administradores.AnyAsync(a => a.Email == "admin@rotacred.com.br"))
            db.Administradores.Add(new Administrador("Administrador do sistema", "admin@rotacred.com.br", hash));

        var padrao = new Plano("Padrão", 149.90m);
        var basico = new Plano("Básico", 99.90m);
        db.Planos.AddRange(padrao, basico);

        // Loja principal, com dono e vendedores
        var principal = NovaLoja(db, "Casa & Conforto Enxovais e Utilidades", docLojaPrincipal, "São Paulo", agora);
        principal.DefinirMinutosPorVisita(12);
        principal.ConfigurarMultaEJuros(false, 2m, 1m);
        db.Assinaturas.Add(new Assinatura(principal.Id, padrao.Id, new DateOnly(2026, 3, 2), 14, 5));

        db.Usuarios.Add(new Usuario(principal.Id, "Gustavo Almeida", "gustavo@casaeconforto.com.br", hash, PerfilUsuario.Dono));

        var carlos = new Usuario(principal.Id, "Carlos Eduardo Mendes", "carlos.rota@casaeconforto.com.br", hash, PerfilUsuario.Vendedor);
        carlos.DefinirExpediente(new TimeOnly(8, 30), new TimeOnly(17, 30));
        carlos.DefinirPartida(-23.5489, -46.6388, "Depósito Central — Av. Celso Garcia, 820");

        var fernanda = new Usuario(principal.Id, "Fernanda Rocha Lima", "fernanda.rota@casaeconforto.com.br", hash, PerfilUsuario.Vendedor);
        fernanda.DefinirExpediente(new TimeOnly(8, 0), new TimeOnly(17, 0));
        fernanda.DefinirPartida(-23.5201, -46.5920, "Base Zona Norte — Rua Voluntários da Pátria, 1410");

        var roberto = new Usuario(principal.Id, "Roberto Alves (Histórico)", "roberto.antigo@casaeconforto.com.br", hash, PerfilUsuario.Vendedor);
        roberto.Desativar(); // RN-07: não loga, mas o histórico fica
        db.Usuarios.AddRange(carlos, fernanda, roberto);

        // Outras lojas, uma em cada situação de assinatura (RN-03), cada uma com um dono
        var atrasada = NovaLoja(db, "Lar Doce Lar Utilidades", "22222222000102", "Guarulhos", agora);
        var assinaturaAtrasada = new Assinatura(atrasada.Id, basico.Id, new DateOnly(2026, 5, 10), 14, 5);
        var vencida = hoje.AddDays(-14);
        assinaturaAtrasada.GerarMensalidade(vencida.Year, vencida.Month, basico.ValorMensal); // vence dia 5, não paga
        db.Assinaturas.Add(assinaturaAtrasada);

        var emTeste = NovaLoja(db, "Bazar da Neide", "33333333000103", "Osasco", agora);
        db.Assinaturas.Add(new Assinatura(emTeste.Id, padrao.Id, hoje.AddDays(-3), 30, 10));

        var ativa = NovaLoja(db, "Enxovais Bom Preço", "44444444000104", "Santo André", agora);
        db.Assinaturas.Add(new Assinatura(ativa.Id, basico.Id, new DateOnly(2026, 5, 10), 14, 20));

        var cancelada = NovaLoja(db, "Casa Bela Porta a Porta", "55555555000105", "Mogi das Cruzes", agora);
        var assinaturaCancelada = new Assinatura(cancelada.Id, padrao.Id, new DateOnly(2026, 5, 10), 14, 10);
        assinaturaCancelada.Cancelar(agora.AddDays(-30));
        db.Assinaturas.Add(assinaturaCancelada);

        var outras = new[] { atrasada, emTeste, ativa, cancelada };
        for (var i = 0; i < outras.Length; i++)
            db.Usuarios.Add(new Usuario(outras[i].Id, $"Dono(a) — {outras[i].NomeFantasia}",
                $"dono{i + 2}@exemplo.com.br", hash, PerfilUsuario.Dono));

        await db.SaveChangesAsync();
        log.LogWarning("Dados de demonstração criados (senha de todas as contas: {Senha}).", SenhaDemo);
    }

    private static Loja NovaLoja(CobrancaDbContext db, string nome, string documento, string cidade, DateTime agora)
    {
        var loja = new Loja(nome, documento, cidade, "SP", agora);
        db.Lojas.Add(loja);
        return loja;
    }
}
