using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Cobranca.Api.Comum;

/// <summary>
/// Servidor de e-mail (SMTP), configurado no .env: Email__Servidor, Email__Porta, Email__Usuario, Email__Senha
/// e Email__Remetente. Funciona com Gmail (senha de app), Brevo, Amazon SES, Zoho e outros.
/// </summary>
public class OpcoesEmail
{
    public string Servidor { get; set; } = "";
    public int Porta { get; set; } = 587;
    public string Usuario { get; set; } = "";
    public string Senha { get; set; } = "";
    public string Remetente { get; set; } = "";
    public string NomeRemetente { get; set; } = "RotaCred";

    public bool Configurado => !string.IsNullOrWhiteSpace(Servidor) && !string.IsNullOrWhiteSpace(Remetente);
}

/// <summary>
/// Endereço público do sistema, usado nos links dos e-mails (ex.: https://app.suaempresa.com.br).
/// Nunca é tirado da requisição: um cabeçalho Host forjado faria o link do e-mail apontar para outro site.
/// </summary>
public class OpcoesSite
{
    public string Endereco { get; set; } = "";

    /// <summary>Em desenvolvimento, sem configuração, é o front do Vite.</summary>
    public string? Base(IWebHostEnvironment ambiente) =>
        !string.IsNullOrWhiteSpace(Endereco) ? Endereco.TrimEnd('/') : ambiente.IsDevelopment() ? "http://localhost:5173" : null;
}

public interface IEnviadorEmail
{
    /// <summary>Devolve false se não foi possível enviar (o motivo vai para o log).</summary>
    Task<bool> EnviarAsync(string para, string nome, string assunto, string texto, CancellationToken ct);
}

public class EnviadorSmtp(OpcoesEmail opcoes, ILogger<EnviadorSmtp> log) : IEnviadorEmail
{
    public async Task<bool> EnviarAsync(string para, string nome, string assunto, string texto, CancellationToken ct)
    {
        var mensagem = new MimeMessage();
        mensagem.From.Add(new MailboxAddress(opcoes.NomeRemetente, opcoes.Remetente));
        mensagem.To.Add(new MailboxAddress(nome, para));
        mensagem.Subject = assunto;
        mensagem.Body = new TextPart("plain") { Text = texto };

        try
        {
            using var smtp = new SmtpClient { Timeout = 20_000 };
            await smtp.ConnectAsync(opcoes.Servidor, opcoes.Porta, SecureSocketOptions.Auto, ct);
            if (!string.IsNullOrEmpty(opcoes.Usuario)) await smtp.AuthenticateAsync(opcoes.Usuario, opcoes.Senha, ct);
            await smtp.SendAsync(new SendRequest(mensagem), ct);
            await smtp.DisconnectAsync(true, ct);
            return true;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Falha ao enviar e-mail \"{Assunto}\" pelo servidor {Servidor}", assunto, opcoes.Servidor);
            return false;
        }
    }
}

/// <summary>
/// Sem SMTP configurado. Em desenvolvimento, o e-mail aparece no log (para testar o fluxo);
/// em produção, só avisa que o e-mail não saiu, sem escrever o link no log.
/// </summary>
public class EnviadorSemSmtp(IWebHostEnvironment ambiente, ILogger<EnviadorSemSmtp> log) : IEnviadorEmail
{
    public Task<bool> EnviarAsync(string para, string nome, string assunto, string texto, CancellationToken ct)
    {
        if (ambiente.IsDevelopment())
        {
            log.LogWarning("E-mail não configurado. Mensagem para {Para}:\n{Assunto}\n{Texto}", para, assunto, texto);
            return Task.FromResult(true);
        }
        log.LogWarning("E-mail não configurado (Email__Servidor no .env): \"{Assunto}\" para {Para} não foi enviado.", assunto, para);
        return Task.FromResult(false);
    }
}
