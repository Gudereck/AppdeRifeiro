import React, { useState } from 'react';
import { AlertCircle, ArrowLeft, CheckCircle2, Eye, EyeOff, KeyRound, Loader2, LogIn, MailCheck } from 'lucide-react';
import { MarcaVertize } from './Logo';
import { InstalarApp } from './InstalarApp';

interface LoginScreenProps {
  /** Devolve uma mensagem de erro, ou null se entrou. */
  onEntrar: (email: string, senha: string) => Promise<string | null>;
  /** Pede o link por e-mail. Devolve a mensagem para mostrar (de sucesso ou de erro). */
  onEsqueci: (email: string) => Promise<{ ok: boolean; mensagem: string }>;
  /** Cria a senha nova com o código do link. Devolve o erro, ou null se deu certo. */
  onRedefinir: (codigo: string, novaSenha: string) => Promise<string | null>;
}

type Modo = 'entrar' | 'esqueci' | 'redefinir';

/** O link do e-mail abre o sistema com ?redefinir=<código>. */
const codigoDoLink = () => {
  try {
    return new URLSearchParams(window.location.search).get('redefinir');
  } catch {
    return null;
  }
};
const limparLink = () => {
  try {
    window.history.replaceState(null, '', window.location.pathname);
  } catch {
    /* sem histórico: o código só continua na barra de endereço */
  }
};

const classeCampo =
  'w-full rounded-lg border border-slate-300 bg-white px-3 py-2.5 text-sm focus:border-emerald-600 focus:outline-none focus:ring-2 focus:ring-emerald-600/20';
const classeBotao =
  'btn-tactile inline-flex w-full items-center justify-center gap-2 rounded-lg bg-emerald-600 py-2.5 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-70';

export const LoginScreen: React.FC<LoginScreenProps> = ({ onEntrar, onEsqueci, onRedefinir }) => {
  const [codigo] = useState(codigoDoLink);
  const [modo, setModo] = useState<Modo>(codigo ? 'redefinir' : 'entrar');
  const [email, setEmail] = useState('');
  const [aviso, setAviso] = useState<string | null>(null);

  const voltar = (mensagem?: string) => {
    setAviso(mensagem ?? null);
    setModo('entrar');
  };

  return (
    <div className="flex min-h-screen flex-col bg-slate-50 lg:flex-row">
      {/* Lado de apresentação */}
      <div className="relative flex flex-col justify-between overflow-hidden bg-[#0E2A22] px-6 py-8 text-white lg:w-[44%] lg:px-12 lg:py-12">
        {/* Rota de fundo: caminhos que ligam pontos, o desenho da marca */}
        <svg className="pointer-events-none absolute inset-0 h-full w-full opacity-[0.14]" viewBox="0 0 400 600" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
          <path d="M-20 470 C 80 420, 120 520, 210 450 S 330 330, 420 380" fill="none" stroke="#10B981" strokeWidth="3" />
          <path d="M-20 140 C 90 200, 160 90, 250 150 S 360 250, 420 200" fill="none" stroke="#10B981" strokeWidth="2" strokeDasharray="2 12" strokeLinecap="round" />
          <circle cx="210" cy="450" r="7" fill="#10B981" />
          <circle cx="250" cy="150" r="6" fill="#10B981" />
        </svg>
        <MarcaVertize clara tamanho={44} frase className="relative" />
        <div className="relative mt-8 lg:mt-0">
          <h1 className="text-2xl font-bold leading-tight lg:text-4xl">Venda de porta em porta e cobre na rota certa.</h1>
          <p className="mt-3 max-w-md text-emerald-50/80">
            Cada vendedor recebe a rota do dia com quem precisa pagar, na ordem mais curta. A loja acompanha tudo de longe.
          </p>
        </div>
        <p className="relative mt-8 hidden text-sm text-emerald-100/70 lg:block">Funciona no navegador do celular. Se quiser, instale o ícone na tela inicial.</p>
      </div>

      <div className="flex flex-1 items-center justify-center px-4 py-10 sm:px-6">
        <div className="w-full max-w-sm">
          {modo === 'entrar' && (
            <Entrar email={email} setEmail={setEmail} aviso={aviso} onEntrar={onEntrar} onEsqueci={() => { setAviso(null); setModo('esqueci'); }} />
          )}
          {modo === 'esqueci' && <Esqueci emailInicial={email} onEsqueci={onEsqueci} onVoltar={() => voltar()} />}
          {modo === 'redefinir' && codigo && (
            <Redefinir
              codigo={codigo}
              onRedefinir={onRedefinir}
              onPronto={() => { limparLink(); voltar('Senha nova criada. Entre com ela.'); }}
              onPedirOutro={() => { limparLink(); setModo('esqueci'); }}
            />
          )}
        </div>
      </div>
    </div>
  );
};

function Entrar(props: {
  email: string;
  setEmail: (v: string) => void;
  aviso: string | null;
  onEntrar: LoginScreenProps['onEntrar'];
  onEsqueci: () => void;
}) {
  const [senha, setSenha] = useState('');
  const [verSenha, setVerSenha] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [entrando, setEntrando] = useState(false);

  const entrar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (entrando) return;
    if (!props.email.trim() || !senha) return setErro('Preencha o e-mail e a senha.');
    setEntrando(true);
    const falha = await props.onEntrar(props.email, senha);
    setEntrando(false); // se entrou, esta tela some
    setErro(falha);
  };

  return (
    <>
      <h2 className="text-xl font-bold text-slate-900">Entrar</h2>
      <p className="mt-1 text-sm text-slate-600">Use o e-mail e a senha que a sua loja cadastrou.</p>

      {props.aviso && (
        <p role="status" className="mt-4 flex items-start gap-2 rounded-lg bg-emerald-50 px-3 py-2.5 text-sm font-medium text-emerald-800">
          <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" /> {props.aviso}
        </p>
      )}

      <form onSubmit={entrar} className="mt-6 space-y-4" noValidate>
        <label className="block">
          <span className="mb-1 block text-sm font-medium text-slate-700">E-mail</span>
          <input
            type="email"
            autoComplete="username"
            value={props.email}
            onChange={(e) => { props.setEmail(e.target.value); setErro(null); }}
            className={classeCampo}
            placeholder="voce@sualoja.com.br"
          />
        </label>

        <div>
          <div className="mb-1 flex items-baseline justify-between">
            <label htmlFor="senha" className="text-sm font-medium text-slate-700">
              Senha
            </label>
            <button type="button" onClick={props.onEsqueci} className="text-sm font-semibold text-emerald-700 hover:underline">
              Esqueci a senha
            </button>
          </div>
          <span className="relative block">
            <input
              id="senha"
              type={verSenha ? 'text' : 'password'}
              autoComplete="current-password"
              value={senha}
              onChange={(e) => { setSenha(e.target.value); setErro(null); }}
              className={`${classeCampo} pr-10`}
            />
            <button
              type="button"
              onClick={() => setVerSenha((v) => !v)}
              className="absolute inset-y-0 right-0 flex items-center px-3 text-slate-500 hover:text-slate-800"
              aria-label={verSenha ? 'Esconder senha' : 'Mostrar senha'}
            >
              {verSenha ? <EyeOff className="h-4 w-4" /> : <Eye className="h-4 w-4" />}
            </button>
          </span>
        </div>

        <Erro texto={erro} />

        <button type="submit" disabled={entrando} className={classeBotao}>
          {entrando ? <Loader2 className="h-4 w-4 animate-spin" /> : <LogIn className="h-4 w-4" />}
          {entrando ? 'Entrando…' : 'Entrar'}
        </button>
      </form>
      <InstalarApp jeito="login" />
    </>
  );
}

function Esqueci(props: { emailInicial: string; onEsqueci: LoginScreenProps['onEsqueci']; onVoltar: () => void }) {
  const [email, setEmail] = useState(props.emailInicial);
  const [erro, setErro] = useState<string | null>(null);
  const [enviado, setEnviado] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  const enviar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (enviando) return;
    if (!email.includes('@')) return setErro('Digite o e-mail da sua conta.');
    setEnviando(true);
    const r = await props.onEsqueci(email.trim());
    setEnviando(false);
    if (r.ok) setEnviado(r.mensagem);
    else setErro(r.mensagem);
  };

  return (
    <>
      <button type="button" onClick={props.onVoltar} className="mb-6 inline-flex items-center gap-1.5 text-sm font-semibold text-slate-600 hover:text-slate-900">
        <ArrowLeft className="h-4 w-4" /> Voltar para o login
      </button>
      <h2 className="text-xl font-bold text-slate-900">Esqueci a senha</h2>

      {enviado ? (
        <div className="mt-6 space-y-4">
          <p className="flex items-start gap-2 rounded-lg bg-emerald-50 px-3 py-3 text-sm font-medium text-emerald-800">
            <MailCheck className="mt-0.5 h-4 w-4 shrink-0" /> {enviado}
          </p>
          <p className="text-sm text-slate-600">
            O link vale por 1 hora. Não chegou? Vendedor pode pedir ao dono da loja uma senha nova, na aba Vendedores.
          </p>
        </div>
      ) : (
        <form onSubmit={enviar} className="mt-6 space-y-4" noValidate>
          <p className="text-sm text-slate-600">Digite o e-mail da sua conta. Vamos mandar um link para você criar uma senha nova.</p>
          <label className="block">
            <span className="mb-1 block text-sm font-medium text-slate-700">E-mail</span>
            <input type="email" autoComplete="username" value={email} onChange={(e) => { setEmail(e.target.value); setErro(null); }} className={classeCampo} />
          </label>
          <Erro texto={erro} />
          <button type="submit" disabled={enviando} className={classeBotao}>
            {enviando && <Loader2 className="h-4 w-4 animate-spin" />}
            {enviando ? 'Enviando…' : 'Enviar link'}
          </button>
        </form>
      )}
    </>
  );
}

function Redefinir(props: { codigo: string; onRedefinir: LoginScreenProps['onRedefinir']; onPronto: () => void; onPedirOutro: () => void }) {
  const [senha, setSenha] = useState('');
  const [confirmacao, setConfirmacao] = useState('');
  const [erro, setErro] = useState<string | null>(null);
  const [linkVencido, setLinkVencido] = useState(false);
  const [salvando, setSalvando] = useState(false);

  const salvar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (salvando) return;
    if (senha.length < 8) return setErro('A senha nova precisa ter pelo menos 8 caracteres.');
    if (senha !== confirmacao) return setErro('As duas senhas não são iguais.');
    setSalvando(true);
    const falha = await props.onRedefinir(props.codigo, senha);
    setSalvando(false);
    if (!falha) return props.onPronto();
    setErro(falha);
    setLinkVencido(/link/i.test(falha));
  };

  return (
    <>
      <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-emerald-50 text-emerald-700">
        <KeyRound className="h-5 w-5" />
      </span>
      <h2 className="mt-4 text-xl font-bold text-slate-900">Criar senha nova</h2>
      <p className="mt-1 text-sm text-slate-600">Use pelo menos 8 caracteres. Depois é só entrar com ela.</p>
      <form onSubmit={salvar} className="mt-6 space-y-4" noValidate>
        <label className="block">
          <span className="mb-1 block text-sm font-medium text-slate-700">Senha nova</span>
          <input type="password" autoComplete="new-password" value={senha} onChange={(e) => { setSenha(e.target.value); setErro(null); }} className={classeCampo} />
        </label>
        <label className="block">
          <span className="mb-1 block text-sm font-medium text-slate-700">Repita a senha nova</span>
          <input type="password" autoComplete="new-password" value={confirmacao} onChange={(e) => { setConfirmacao(e.target.value); setErro(null); }} className={classeCampo} />
        </label>
        <Erro texto={erro} />
        {linkVencido && (
          <button type="button" onClick={props.onPedirOutro} className="text-sm font-semibold text-emerald-700 hover:underline">
            Pedir um link novo
          </button>
        )}
        <button type="submit" disabled={salvando} className={classeBotao}>
          {salvando && <Loader2 className="h-4 w-4 animate-spin" />}
          {salvando ? 'Salvando…' : 'Salvar senha nova'}
        </button>
      </form>
    </>
  );
}

function Erro({ texto }: { texto: string | null }) {
  if (!texto) return null;
  return (
    <p role="alert" className="flex items-start gap-2 rounded-lg bg-red-50 px-3 py-2.5 text-sm font-medium text-red-700">
      <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {texto}
    </p>
  );
}
