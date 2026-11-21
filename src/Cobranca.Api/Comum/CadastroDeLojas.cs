using System.Security.Cryptography;
using Cobranca.Domain;
using Cobranca.Domain.Comum;
using Cobranca.Domain.Entidades;
using Cobranca.Infrastructure.Dados;
using Microsoft.EntityFrameworkCore;

namespace Cobranca.Api.Comum;

public record NovaLoja(
    string NomeFantasia, string Documento, string Cidade, string UF, string? Telefone,
    string DonoNome, string DonoEmail, string? DonoSenha,
    decimal ValorMensal = 0, int DiasTeste = 30, int? DiaVencimento = null);

/// <summary>Loja criada e a senha inicial do dono (gerada quando não foi informada): mostrada uma vez só.</summary>
public record LojaCriada(Loja Loja, Usuario Dono, string SenhaInicial, bool SenhaGerada);

/// <summary>Cadastro de lojas, usado pelo painel do administrador e pelo comando criar-loja.</summary>
public static class CadastroDeLojas
{
    public static async Task<LojaCriada> CriarAsync(CobrancaDbContext db, NovaLoja n, DateTime agora, DateOnly hoje, CancellationToken ct)
    {
        var email = (n.DonoEmail ?? "").Trim().ToLowerInvariant();
        if (!email.Contains('@')) throw new RegraDeNegocioException("RN-06", "Informe o e-mail do dono.");
        await ExigirEmailLivreAsync(db, email, null, ct);
        await ExigirDocumentoLivreAsync(db, n.Documento, null, ct);
        if (n.DiasTeste is < 0 or > 365) throw new RegraDeNegocioException("RN-03", "O período de teste vai de 0 a 365 dias.");
        if (n.ValorMensal < 0 || decimal.Round(n.ValorMensal, 2) != n.ValorMensal)
            throw new RegraDeNegocioException("RN-03", "Informe um valor de mensalidade válido (zero ou mais, até 2 casas).");
        var digitos = new string((n.Documento ?? "").Where(char.IsDigit).ToArray());
        if (digitos.Length == 0) throw new RegraDeNegocioException("RN-01", "Informe o CPF ou o CNPJ da loja.");

        var senhaGerada = string.IsNullOrEmpty(n.DonoSenha);
        var senha = senhaGerada ? GerarSenha() : n.DonoSenha!;
        if (senha.Length < Senhas.TamanhoMinimo)
            throw new RegraDeNegocioException("RN-06", $"A senha precisa ter pelo menos {Senhas.TamanhoMinimo} caracteres.");

        var loja = new Loja(n.NomeFantasia ?? "", digitos, n.Cidade ?? "", n.UF ?? "", agora, n.Telefone);
        var dono = new Usuario(loja.Id, n.DonoNome ?? "", email, Senhas.GerarHash(senha), PerfilUsuario.Dono);
        if (string.IsNullOrWhiteSpace(dono.Nome)) throw new RegraDeNegocioException("RN-06", "Informe o nome do dono.");
        var plano = await PlanoComValorAsync(db, n.ValorMensal, ct);
        var assinatura = new Assinatura(loja.Id, plano.Id, hoje, n.DiasTeste, n.DiaVencimento ?? Math.Min(hoje.Day, 28));

        db.Lojas.Add(loja);
        db.Assinaturas.Add(assinatura);
        db.Usuarios.Add(dono);
        await db.SaveChangesAsync(ct);
        return new LojaCriada(loja, dono, senha, senhaGerada);
    }

    /// <summary>O e-mail é o login no sistema todo: não pode repetir entre lojas nem com um administrador.</summary>
    public static async Task ExigirEmailLivreAsync(CobrancaDbContext db, string email, Guid? exceto, CancellationToken ct)
    {
        if (await db.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email && u.Id != exceto, ct)
            || await db.Administradores.AnyAsync(a => a.Email == email, ct))
            throw new RegraDeNegocioException("RN-06", $"O e-mail {email} já está em uso.");
    }

    public static async Task ExigirDocumentoLivreAsync(CobrancaDbContext db, string? documento, Guid? exceto, CancellationToken ct)
    {
        var digitos = new string((documento ?? "").Where(char.IsDigit).ToArray());
        if (digitos.Length > 0 && await db.Lojas.AnyAsync(l => l.Documento == digitos && l.Id != exceto, ct))
            throw new RegraDeNegocioException("RN-01", "Já existe uma loja com este CPF ou CNPJ.");
    }

    /// <summary>Reaproveita um plano ativo com o mesmo valor, ou cria um.</summary>
    public static async Task<Plano> PlanoComValorAsync(CobrancaDbContext db, decimal valor, CancellationToken ct) =>
        await db.Planos.FirstOrDefaultAsync(p => p.Ativo && p.ValorMensal == valor, ct)
        ?? db.Planos.Add(new Plano(valor == 0 ? "Grátis" : $"Padrão {valor:0.00}", valor)).Entity;

    /// <summary>Senha inicial fácil de ditar: sem letras que se confundem (l, 1, O, 0).</summary>
    private static string GerarSenha()
    {
        const string letras = "abcdefghjkmnpqrstuvwxyz";
        const string numeros = "23456789";
        Span<char> s = stackalloc char[10];
        for (var i = 0; i < s.Length; i++)
        {
            var fonte = i is 4 or 9 ? numeros : letras;
            s[i] = fonte[RandomNumberGenerator.GetInt32(fonte.Length)];
        }
        return new string(s);
    }
}
