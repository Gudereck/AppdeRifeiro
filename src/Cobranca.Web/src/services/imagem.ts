import { enviarFoto, type TipoFoto } from './api';

/**
 * Reduz a foto tirada no celular (geralmente 3–12 MB) para no máximo `lado` pixels e devolve um JPEG.
 * Redesenhar no canvas também apaga os dados escondidos da foto (como a localização do GPS).
 */
export function reduzirFotoBlob(arquivo: File, lado = 800, qualidade = 0.8): Promise<Blob> {
  return new Promise((resolve, reject) => {
    if (!arquivo.type.startsWith('image/')) return reject(new Error('O arquivo não é uma imagem.'));
    const url = URL.createObjectURL(arquivo);
    const img = new Image();
    img.onload = () => {
      const escala = Math.min(1, lado / Math.max(img.width, img.height));
      const canvas = document.createElement('canvas');
      canvas.width = Math.round(img.width * escala);
      canvas.height = Math.round(img.height * escala);
      canvas.getContext('2d')!.drawImage(img, 0, 0, canvas.width, canvas.height);
      URL.revokeObjectURL(url);
      canvas.toBlob((b) => (b ? resolve(b) : reject(new Error('Não foi possível preparar a foto.'))), 'image/jpeg', qualidade);
    };
    img.onerror = () => {
      URL.revokeObjectURL(url);
      reject(new Error('Não foi possível abrir a foto.'));
    };
    img.src = url;
  });
}

const paraDataUrl = (b: Blob) =>
  new Promise<string>((resolve, reject) => {
    const leitor = new FileReader();
    leitor.onload = () => resolve(leitor.result as string);
    leitor.onerror = () => reject(new Error('Não foi possível ler a foto.'));
    leitor.readAsDataURL(b);
  });

export interface FotoPronta {
  /** O que guardar no registro: o endereço no servidor ou, sem servidor, a própria foto. */
  url: string;
  /** Para mostrar na tela agora, sem baixar de novo. */
  previa: string;
  /** false quando ficou só no aparelho (sem login pela API ou sem internet). */
  noServidor: boolean;
}

/** Reduz a foto e envia ao servidor; se não der para enviar, guarda no aparelho. */
export async function prepararFoto(arquivo: File, tipo: TipoFoto): Promise<FotoPronta> {
  const blob = await reduzirFotoBlob(arquivo);
  const previa = await paraDataUrl(blob);
  const url = await enviarFoto(tipo, blob); // lança ErroFoto se o servidor recusar
  return url ? { url, previa, noServidor: true } : { url: previa, previa, noServidor: false };
}
