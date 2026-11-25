import { useState, type ReactNode } from 'react';
import { Download, EllipsisVertical, Share, SquarePlus, Smartphone } from 'lucide-react';
import { Folha } from './Folha';
import { SimboloVertize } from './Logo';
import { useInstalacao } from '../services/instalar';

/**
 * Botão "Instalar o app": põe o ícone da Vertize na tela inicial do celular.
 * Onde o navegador permite (Android/Chrome com HTTPS), abre a janela de instalação dele;
 * no iPhone e nos outros casos, mostra o passo a passo.
 * Some quando o sistema já está aberto pelo ícone instalado.
 */
export function InstalarApp({ jeito }: { jeito: 'topo' | 'login' }) {
  const instalacao = useInstalacao();
  const [passos, setPassos] = useState(false);
  if (instalacao.instalado) return null;

  const clicar = async () => {
    if (instalacao.podeInstalarDireto) await instalacao.instalarDireto();
    else setPassos(true);
  };

  return (
    <>
      {jeito === 'topo' ? (
        <button
          type="button"
          onClick={clicar}
          title="Instalar o app no celular"
          // O topo das telas é verde-escuro (faixa-marca): botão claro, como o "Sair" ao lado.
          className="btn-tactile inline-flex items-center gap-1.5 rounded-xl bg-white/10 px-3 py-2 text-sm font-semibold text-white ring-1 ring-inset ring-white/15 hover:bg-white/15"
        >
          <Download className="h-4 w-4" />
          <span className="hidden lg:inline">Instalar o app</span>
          <span className="sr-only lg:hidden">Instalar o app</span>
        </button>
      ) : (
        <button
          type="button"
          onClick={clicar}
          className="btn-tactile mt-6 flex w-full items-center gap-3 rounded-xl border border-slate-200 bg-white px-4 py-3 text-left hover:bg-slate-50"
        >
          <Smartphone className="h-5 w-5 shrink-0 text-emerald-700" />
          <span className="flex-1">
            <span className="block text-sm font-semibold text-slate-900">Instalar o app no celular</span>
            <span className="block text-xs text-slate-600">Deixa o ícone da Vertize na tela inicial</span>
          </span>
          <Download className="h-4 w-4 shrink-0 text-slate-400" />
        </button>
      )}
      {passos && <PassoAPasso plataforma={instalacao.plataforma} onFechar={() => setPassos(false)} />}
    </>
  );
}

function PassoAPasso({ plataforma, onFechar }: { plataforma: 'ios' | 'android' | 'computador'; onFechar: () => void }) {
  const ios = plataforma === 'ios';
  return (
    <Folha titulo="Instalar o app" subtitulo="O ícone da Vertize fica na tela inicial, como um aplicativo." onFechar={onFechar}>
      <div className="space-y-5 px-5 pb-6 pt-4">
        <div className="flex items-center gap-3 rounded-xl bg-slate-50 p-3">
          <span className="flex h-12 w-12 items-center justify-center rounded-xl bg-[#0E2A22]">
            <SimboloVertize versao="clara" tamanho={30} furo="#0E2A22" />
          </span>
          <div>
            <p className="font-semibold text-slate-900">Vertize</p>
            <p className="text-xs text-slate-600">Abre direto no sistema, sem digitar o endereço.</p>
          </div>
        </div>

        {ios ? (
          <ol className="space-y-3 text-sm text-slate-800">
            <Passo n={1}>
              Abra este endereço no <strong>Safari</strong> (no Chrome do iPhone também funciona).
            </Passo>
            <Passo n={2}>
              Toque em <strong>Compartilhar</strong> <Share className="inline h-4 w-4 align-text-bottom text-sky-600" aria-label="ícone de compartilhar" />, na barra de baixo
              (ou no topo, no iPad).
            </Passo>
            <Passo n={3}>
              Role a lista e toque em <strong>Adicionar à Tela de Início</strong>{' '}
              <SquarePlus className="inline h-4 w-4 align-text-bottom" aria-label="ícone de adicionar" />.
            </Passo>
            <Passo n={4}>
              Toque em <strong>Adicionar</strong>, no canto de cima.
            </Passo>
          </ol>
        ) : plataforma === 'android' ? (
          <ol className="space-y-3 text-sm text-slate-800">
            <Passo n={1}>
              No <strong>Chrome</strong>, toque no menu <EllipsisVertical className="inline h-4 w-4 align-text-bottom" aria-label="três pontinhos" />, no canto de cima.
            </Passo>
            <Passo n={2}>
              Toque em <strong>Instalar app</strong> ou em <strong>Adicionar à tela inicial</strong>.
            </Passo>
            <Passo n={3}>
              Confirme em <strong>Instalar</strong> (ou <strong>Adicionar</strong>).
            </Passo>
          </ol>
        ) : (
          <ol className="space-y-3 text-sm text-slate-800">
            <Passo n={1}>
              No celular, abra este mesmo endereço: <strong className="break-all">{window.location.host}</strong>.
            </Passo>
            <Passo n={2}>
              Entre aqui de novo pelo celular e toque em <strong>Instalar o app no celular</strong>.
            </Passo>
            <Passo n={3}>
              No computador, o Chrome e o Edge também instalam: procure o ícone de instalar na barra de endereço.
            </Passo>
          </ol>
        )}

        <button
          type="button"
          onClick={onFechar}
          className="btn-tactile w-full rounded-lg bg-emerald-600 py-2.5 text-sm font-semibold text-white hover:bg-emerald-700"
        >
          Entendi
        </button>
      </div>
    </Folha>
  );
}

function Passo({ n, children }: { n: number; children: ReactNode }) {
  return (
    <li className="flex gap-3">
      <span className="flex h-6 w-6 shrink-0 items-center justify-center rounded-full bg-emerald-100 text-xs font-bold text-emerald-800">{n}</span>
      <span className="pt-0.5 leading-relaxed">{children}</span>
    </li>
  );
}
