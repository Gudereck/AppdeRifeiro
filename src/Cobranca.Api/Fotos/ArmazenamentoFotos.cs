using System.Text.RegularExpressions;

namespace Cobranca.Api.Fotos;

/// <summary>
/// Para que serve a foto. Só a do produto é pública (é o catálogo);
/// recibo, ocorrência, despesa e assinatura do cliente só a própria loja abre.
/// </summary>
public enum TipoFoto { Produtos, Recibos, Ocorrencias, Despesas, Assinaturas }

public static class TiposFoto
{
    /// <summary>Aceita só o nome ("recibos"), nunca o número do enum.</summary>
    public static bool TryParse(string? texto, out TipoFoto tipo)
    {
        tipo = default;
        return !string.IsNullOrEmpty(texto) && texto.All(char.IsLetter) && Enum.TryParse(texto, ignoreCase: true, out tipo);
    }

    public static string Pasta(TipoFoto t) => t.ToString().ToLowerInvariant();
    public static bool Publica(TipoFoto t) => t == TipoFoto.Produtos;
}

/// <summary>Formato de imagem aceito, reconhecido pelos primeiros bytes do arquivo (não pelo nome nem pelo que o celular diz).</summary>
public record FormatoImagem(string Extensao, string ContentType)
{
    public static readonly FormatoImagem Jpeg = new("jpg", "image/jpeg");
    public static readonly FormatoImagem Png = new("png", "image/png");
    public static readonly FormatoImagem Webp = new("webp", "image/webp");

    public static FormatoImagem? Detectar(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return Jpeg;
        if (b.Length >= 8 && b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return Png;
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return Webp;
        return null;
    }

    public static FormatoImagem? PorExtensao(string ext) => ext switch
    {
        "jpg" => Jpeg,
        "png" => Png,
        "webp" => Webp,
        _ => null,
    };
}

/// <summary>
/// Onde os arquivos das fotos ficam. O banco guarda só o endereço (a "chave").
/// Hoje é uma pasta no disco; para usar S3/R2 depois, basta outra implementação desta interface.
/// </summary>
public interface IArmazenamentoFotos
{
    /// <summary>Grava e devolve a chave: "{loja}/{tipo}/{arquivo}".</summary>
    Task<string> SalvarAsync(Guid lojaId, TipoFoto tipo, FormatoImagem formato, Stream conteudo, CancellationToken ct);
    /// <summary>Abre para leitura, ou null se não existir.</summary>
    Stream? Abrir(Guid lojaId, TipoFoto tipo, string arquivo);
}

public sealed partial class FotosEmDisco : IArmazenamentoFotos
{
    private readonly string _raiz;

    public FotosEmDisco(string raiz)
    {
        _raiz = Path.GetFullPath(raiz);
        Directory.CreateDirectory(_raiz);
    }

    public string Raiz => _raiz;

    // Nome sempre gerado aqui: 32 letras hexadecimais + extensão. Impede "../" e nomes adivinháveis.
    [GeneratedRegex(@"^[0-9a-f]{32}\.(jpg|png|webp)$")]
    public static partial Regex NomeValido();

    public async Task<string> SalvarAsync(Guid lojaId, TipoFoto tipo, FormatoImagem formato, Stream conteudo, CancellationToken ct)
    {
        var pasta = Path.Combine(_raiz, lojaId.ToString(), TiposFoto.Pasta(tipo));
        Directory.CreateDirectory(pasta);
        var arquivo = $"{Guid.NewGuid():N}.{formato.Extensao}";
        var destino = Path.Combine(pasta, arquivo);
        var temporario = destino + ".parcial";

        // Grava num arquivo temporário e só depois renomeia: ninguém lê uma foto pela metade.
        await using (var saida = new FileStream(temporario, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            await conteudo.CopyToAsync(saida, ct);
        File.Move(temporario, destino);

        return $"{lojaId}/{TiposFoto.Pasta(tipo)}/{arquivo}";
    }

    public Stream? Abrir(Guid lojaId, TipoFoto tipo, string arquivo)
    {
        if (!NomeValido().IsMatch(arquivo)) return null;
        var caminho = Path.Combine(_raiz, lojaId.ToString(), TiposFoto.Pasta(tipo), arquivo);
        return File.Exists(caminho) ? new FileStream(caminho, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null;
    }
}
