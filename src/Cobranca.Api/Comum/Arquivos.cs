using System.Text.RegularExpressions;

namespace Cobranca.Api.Comum;

public class OpcoesArquivos
{
    /// <summary>Pasta onde as fotos ficam (no Docker, um volume). Padrão: "arquivos" ao lado da API.</summary>
    public string Pasta { get; set; } = "arquivos";
}

/// <summary>
/// Guarda as fotos no disco e devolve o caminho relativo gravado no banco ("arquivos/abc.jpg").
/// O front monta o endereço completo. Só aceita imagens pequenas (o celular já reduz antes de enviar).
/// </summary>
public partial class Arquivos(OpcoesArquivos opcoes, IWebHostEnvironment ambiente)
{
    public const string Prefixo = "arquivos/";
    public const int TamanhoMaximo = 2 * 1024 * 1024;

    private static readonly Dictionary<string, string> Extensoes = new()
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
    };

    public string PastaCompleta => Path.GetFullPath(Path.Combine(ambiente.ContentRootPath, opcoes.Pasta));

    /// <summary>Recebe a foto como data URL ("data:image/jpeg;base64,..."). Devolve null se não for uma imagem válida.</summary>
    public async Task<string?> SalvarAsync(string? dataUrl, CancellationToken ct)
    {
        var m = DataUrl().Match(dataUrl ?? "");
        if (!m.Success || !Extensoes.TryGetValue(m.Groups[1].Value, out var extensao)) return null;

        byte[] bytes;
        try { bytes = Convert.FromBase64String(m.Groups[2].Value); }
        catch (FormatException) { return null; }
        if (bytes.Length is 0 or > TamanhoMaximo) return null;

        Directory.CreateDirectory(PastaCompleta);
        var nome = $"{Guid.CreateVersion7():N}{extensao}";
        await File.WriteAllBytesAsync(Path.Combine(PastaCompleta, nome), bytes, ct);
        return Prefixo + nome;
    }

    /// <summary>Apaga a foto antiga quando é trocada (ignora caminhos que não são desta pasta).</summary>
    public void Apagar(string? caminho)
    {
        if (caminho is null || !caminho.StartsWith(Prefixo)) return;
        var nome = Path.GetFileName(caminho[Prefixo.Length..]);
        var arquivo = Path.Combine(PastaCompleta, nome);
        if (File.Exists(arquivo)) File.Delete(arquivo);
    }

    /// <summary>Só nomes gerados por <see cref="SalvarAsync"/>: impede pedir arquivos fora da pasta.</summary>
    public static bool NomeValido(string nome) => NomeGerado().IsMatch(nome);

    [GeneratedRegex(@"^[a-f0-9]{32}\.(jpg|png|webp)$")]
    private static partial Regex NomeGerado();

    [GeneratedRegex(@"^data:(image/[a-z]+);base64,([A-Za-z0-9+/=]+)$")]
    private static partial Regex DataUrl();
}
