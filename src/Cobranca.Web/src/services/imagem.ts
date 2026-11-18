/**
 * Reduz a foto tirada no celular (geralmente 3–12 MB) para no máximo `lado` pixels
 * e devolve um JPEG em data URL. Quando existir a API, este arquivo é o que vai no upload.
 */
export function reduzirFoto(arquivo: File, lado = 800, qualidade = 0.8): Promise<string> {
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
      resolve(canvas.toDataURL('image/jpeg', qualidade));
    };
    img.onerror = () => {
      URL.revokeObjectURL(url);
      reject(new Error('Não foi possível abrir a foto.'));
    };
    img.src = url;
  });
}
