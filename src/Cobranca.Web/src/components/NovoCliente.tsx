import React, { useState } from 'react';
import { AlertCircle, CheckCircle2, Loader2, LocateFixed } from 'lucide-react';
import { Loja } from '../types/domain';
import { novoId } from '../services/api';
import { Campo, classeCampo, Folha } from './Folha';

export interface ClienteNovo {
  id: string;
  nome: string;
  telefone: string;
  endereco: { logradouro: string; numero: string; bairro: string; cidade: string; uf: string; complemento?: string; referencia?: string };
  latitude?: number;
  longitude?: number;
}

interface NovoClienteProps {
  loja: Loja;
  /** Devolve a mensagem de erro, ou null se cadastrou. */
  onCriar: (c: ClienteNovo) => Promise<string | null>;
  onFechar: () => void;
}

/** RN-14: nome, telefone e endereço. A localização (RN-15) coloca o cliente na rota de cobrança. */
export function NovoCliente({ loja, onCriar, onFechar }: NovoClienteProps) {
  const [id] = useState(novoId);
  const [f, setF] = useState({
    nome: '', telefone: '', logradouro: '', numero: '', complemento: '', bairro: '',
    cidade: loja.cidade ?? '', uf: loja.uf ?? '', referencia: '',
  });
  const [local, setLocal] = useState<{ latitude: number; longitude: number } | null>(null);
  const [buscandoLocal, setBuscandoLocal] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  const campo = (k: keyof typeof f) => ({
    value: f[k],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) => {
      setF((x) => ({ ...x, [k]: e.target.value }));
      setErro(null);
    },
  });

  // O navegador só libera o GPS em sites com HTTPS (ou no próprio computador).
  const gpsDisponivel = typeof navigator !== 'undefined' && 'geolocation' in navigator && window.isSecureContext;

  const pegarLocal = () => {
    setBuscandoLocal(true);
    navigator.geolocation.getCurrentPosition(
      (p) => {
        setLocal({ latitude: Math.round(p.coords.latitude * 1e6) / 1e6, longitude: Math.round(p.coords.longitude * 1e6) / 1e6 });
        setBuscandoLocal(false);
      },
      () => {
        setErro('Não foi possível pegar a localização. Confira se o GPS está ligado e se o navegador tem permissão.');
        setBuscandoLocal(false);
      },
      { enableHighAccuracy: true, timeout: 15000 },
    );
  };

  const salvar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (enviando) return;
    const t = (s: string) => s.trim();
    if (!t(f.nome) || !t(f.telefone)) return setErro('Preencha o nome e o telefone.');
    if (!t(f.logradouro) || !t(f.numero) || !t(f.bairro)) return setErro('Preencha rua, número e bairro.');
    if (!t(f.cidade) || t(f.uf).length !== 2) return setErro('Preencha a cidade e a sigla do estado (ex.: SP).');
    setEnviando(true);
    const falha = await onCriar({
      id,
      nome: t(f.nome),
      telefone: t(f.telefone),
      endereco: {
        logradouro: t(f.logradouro), numero: t(f.numero), bairro: t(f.bairro), cidade: t(f.cidade), uf: t(f.uf).toUpperCase(),
        complemento: t(f.complemento) || undefined, referencia: t(f.referencia) || undefined,
      },
      ...(local ?? {}),
    });
    setEnviando(false);
    if (falha) return setErro(falha);
    onFechar();
  };

  return (
    <Folha titulo="Novo cliente" subtitulo="O cliente fica na sua carteira." onFechar={onFechar}>
      <form onSubmit={salvar} className="space-y-4 px-5 py-5">
        <Campo rotulo="Nome"><input {...campo('nome')} autoComplete="off" className={classeCampo} /></Campo>
        <Campo rotulo="Telefone"><input {...campo('telefone')} type="tel" inputMode="tel" placeholder="(11) 99999-0000" className={classeCampo} /></Campo>
        <div className="grid grid-cols-4 gap-3">
          <Campo rotulo="Rua" className="col-span-3"><input {...campo('logradouro')} className={classeCampo} /></Campo>
          <Campo rotulo="Número"><input {...campo('numero')} className={classeCampo} /></Campo>
        </div>
        <div className="grid grid-cols-2 gap-3">
          <Campo rotulo="Complemento"><input {...campo('complemento')} placeholder="Casa 2, apto 31" className={classeCampo} /></Campo>
          <Campo rotulo="Bairro"><input {...campo('bairro')} className={classeCampo} /></Campo>
        </div>
        <div className="grid grid-cols-4 gap-3">
          <Campo rotulo="Cidade" className="col-span-3"><input {...campo('cidade')} className={classeCampo} /></Campo>
          <Campo rotulo="UF"><input {...campo('uf')} maxLength={2} className={`${classeCampo} uppercase`} /></Campo>
        </div>
        <Campo rotulo="Ponto de referência"><input {...campo('referencia')} placeholder="Portão azul, perto da padaria" className={classeCampo} /></Campo>

        <div className="rounded-xl border border-dashed border-slate-300 p-3">
          {local ? (
            <p className="flex items-center gap-2 text-sm font-semibold text-emerald-700">
              <CheckCircle2 className="h-4 w-4" /> Localização marcada: o cliente entra na rota de cobrança.
            </p>
          ) : gpsDisponivel ? (
            <button type="button" onClick={pegarLocal} disabled={buscandoLocal} className="btn-tactile inline-flex items-center gap-2 text-sm font-semibold text-emerald-700 disabled:opacity-70">
              {buscandoLocal ? <Loader2 className="h-4 w-4 animate-spin" /> : <LocateFixed className="h-4 w-4" />}
              {buscandoLocal ? 'Pegando a localização…' : 'Estou na casa do cliente: usar minha localização'}
            </button>
          ) : (
            <p className="text-sm text-slate-600">
              A localização pelo GPS só funciona quando o sistema tiver um endereço com HTTPS. Sem ela, o cliente fica fora do
              mapa da rota, mas as cobranças aparecem normalmente.
            </p>
          )}
        </div>

        {erro && (
          <p role="alert" className="flex items-start gap-2 rounded-lg bg-red-50 px-3 py-2.5 text-sm font-medium text-red-700">
            <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {erro}
          </p>
        )}

        <div className="flex gap-3">
          <button type="button" onClick={onFechar} className="btn-tactile flex-1 rounded-xl border border-slate-300 py-3 text-sm font-semibold text-slate-700 hover:bg-slate-50">
            Cancelar
          </button>
          <button type="submit" disabled={enviando} className="btn-tactile inline-flex flex-[2] items-center justify-center gap-2 rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-70">
            {enviando && <Loader2 className="h-4 w-4 animate-spin" />}
            {enviando ? 'Salvando…' : 'Cadastrar cliente'}
          </button>
        </div>
      </form>
    </Folha>
  );
}
