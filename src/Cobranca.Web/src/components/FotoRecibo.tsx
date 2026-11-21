import React, { useEffect, useState } from 'react';
import { Camera, CheckCircle2, ImageOff, Loader2, X } from 'lucide-react';
import { abrirFotoProtegida, fotoPrecisaLogin, type TipoFoto } from '../services/api';
import { prepararFoto, type FotoPronta } from '../services/imagem';

/** Botão de tirar foto (abre a câmera no celular), com prévia, envio ao servidor e opção de remover. */
export function CapturaFoto(props: {
  tipo: TipoFoto;
  foto: FotoPronta | null;
  onFoto: (f: FotoPronta | null) => void;
  onEnviando?: (enviando: boolean) => void;
  rotulo: string;
}) {
  const [enviando, setEnviando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  const escolher = async (e: React.ChangeEvent<HTMLInputElement>) => {
    const arquivo = e.target.files?.[0];
    e.target.value = '';
    if (!arquivo) return;
    setErro(null);
    setEnviando(true);
    props.onEnviando?.(true);
    try {
      props.onFoto(await prepararFoto(arquivo, props.tipo));
    } catch (err) {
      setErro((err as Error).message);
    } finally {
      setEnviando(false);
      props.onEnviando?.(false);
    }
  };

  if (props.foto) {
    return (
      <div className="flex items-center gap-3 rounded-xl border border-emerald-600 bg-emerald-50/60 p-3">
        <img src={props.foto.previa} alt="Foto do recibo" className="h-14 w-14 shrink-0 rounded-lg object-cover" />
        <span className="min-w-0 flex-1">
          <span className="flex items-center gap-1.5 text-sm font-semibold text-slate-900">
            <CheckCircle2 className="h-4 w-4 text-emerald-600" /> Foto adicionada
          </span>
          <span className="block text-xs text-slate-600">
            {props.foto.noServidor ? 'Guardada no servidor.' : 'Guardada só neste aparelho por enquanto.'}
          </span>
        </span>
        <button
          type="button"
          onClick={() => props.onFoto(null)}
          className="btn-tactile rounded-full p-2 text-slate-500 hover:bg-white hover:text-slate-800"
          aria-label="Remover foto"
        >
          <X className="h-4 w-4" />
        </button>
      </div>
    );
  }

  return (
    <div>
      <label
        className={`flex w-full cursor-pointer items-center gap-3 rounded-xl border border-dashed border-slate-300 p-3 text-left hover:bg-slate-50 focus-within:ring-2 focus-within:ring-emerald-600/40 ${
          enviando ? 'pointer-events-none opacity-70' : ''
        }`}
      >
        <input type="file" accept="image/*" capture="environment" onChange={escolher} className="sr-only" aria-label={props.rotulo} />
        <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-slate-100 text-slate-600">
          {enviando ? <Loader2 className="h-5 w-5 animate-spin" /> : <Camera className="h-5 w-5" />}
        </span>
        <span>
          <span className="block text-sm font-semibold text-slate-900">{enviando ? 'Enviando foto…' : props.rotulo}</span>
          <span className="block text-sm text-slate-600">Opcional</span>
        </span>
      </label>
      {erro && <p className="mt-1.5 text-sm font-medium text-red-700">{erro}</p>}
    </div>
  );
}

/** Mostra uma foto guardada. Recibos e assinaturas precisam do login, então são baixados com o token. */
export function FotoGuardada({ url, className, alt = '' }: { url: string; className?: string; alt?: string }) {
  const protegida = fotoPrecisaLogin(url);
  const [src, setSrc] = useState<string | null>(protegida ? null : url);
  const [falhou, setFalhou] = useState(false);

  useEffect(() => {
    if (!protegida) {
      setSrc(url);
      return;
    }
    let local: string | null = null;
    let ativo = true;
    abrirFotoProtegida(url).then((s) => {
      if (!ativo) return s && URL.revokeObjectURL(s);
      local = s;
      if (s) setSrc(s);
      else setFalhou(true);
    });
    return () => {
      ativo = false;
      if (local) URL.revokeObjectURL(local);
    };
  }, [url, protegida]);

  // Endereços antigos dos dados de exemplo ("notinha-x.jpg") não são fotos de verdade.
  const valida = url.startsWith('data:image/') || url.startsWith('/api/fotos/') || url.startsWith('http');
  if (!valida || falhou) {
    return (
      <span className={`flex items-center justify-center bg-slate-100 text-slate-400 ${className ?? ''}`} title="Foto indisponível">
        <ImageOff className="h-4 w-4" />
      </span>
    );
  }
  if (!src) return <span className={`animate-pulse bg-slate-100 ${className ?? ''}`} />;
  return <img src={src} alt={alt} className={`object-cover ${className ?? ''}`} onError={() => setFalhou(true)} />;
}
