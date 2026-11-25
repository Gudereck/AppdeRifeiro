import React, { useState } from 'react';
import { AlertCircle, Eye, EyeOff, Loader2, LogIn } from 'lucide-react';
import { SimboloVertize } from './Logo';
import { Loja, Usuario } from '../types/domain';
import { InstalarApp } from './InstalarApp';

interface LoginScreenProps {
  usuarios: Usuario[];
  lojas: Loja[];
  /** Devolve uma mensagem de erro, ou null se entrou. */
  onEntrar: (email: string, senha: string) => Promise<string | null>;
  /** Só na demonstração: mostra as contas de lojas de exemplo para preencher com um clique. */
  senhaDemo?: string;
}

const NOME_PERFIL = { Admin: 'Administrador', Dono: 'Dono da loja', Vendedor: 'Vendedor' } as const;

export const LoginScreen: React.FC<LoginScreenProps> = ({ usuarios, lojas, onEntrar, senhaDemo }) => {
  const [email, setEmail] = useState('');
  const [senha, setSenha] = useState('');
  const [verSenha, setVerSenha] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [entrando, setEntrando] = useState(false);

  const entrar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (entrando) return;
    if (!email.trim() || !senha) return setErro('Preencha o e-mail e a senha.');
    setEntrando(true);
    const resultado = await onEntrar(email, senha);
    setEntrando(false);
    setErro(resultado);
  };

  const contasDemo = senhaDemo
    ? usuarios.filter((u) => u.perfil !== 'Admin' && (u.lojaId === lojas[0]?.id || u.perfil === 'Dono'))
    : [];

  return (
    <div className="flex min-h-screen flex-col lg:flex-row">
      {/* Lado de apresentação */}
      <div className="flex flex-col justify-between faixa-marca px-6 py-8 text-white lg:w-[44%] lg:px-12 lg:py-12">
        <div className="flex items-center gap-2.5">
          <span className="flex h-10 w-10 items-center justify-center rounded-xl bg-[#0E2A22] ring-1 ring-inset ring-white/15">
            <SimboloVertize versao="clara" tamanho={30} furo="#0E2A22" />
          </span>
          <span className="text-xl font-bold tracking-tight">Vertize</span>
        </div>
        <div className="mt-8 lg:mt-0">
          <h1 className="text-3xl font-bold leading-tight tracking-tight lg:text-5xl">
            Venda de porta em porta e cobre na rota certa.
          </h1>
          <p className="mt-3 max-w-md text-emerald-50/90">
            Cada vendedor recebe a rota do dia com quem precisa pagar, na ordem mais curta. A loja acompanha tudo de
            longe.
          </p>
        </div>
        <p className="mt-8 hidden text-sm text-emerald-100/80 lg:block">Funciona no celular, mesmo sem internet.</p>
      </div>

      {/* Formulário */}
      <div className="flex flex-1 items-center justify-center px-4 py-10 sm:px-6">
        <div className="w-full max-w-sm">
          <h2 className="text-2xl font-bold tracking-tight text-slate-900">Entrar</h2>
          <p className="mt-1 text-sm text-slate-600">Use o e-mail e a senha que a sua loja cadastrou.</p>

          <form onSubmit={entrar} className="mt-6 space-y-4" noValidate>
            <label className="block">
              <span className="mb-1 block text-sm font-medium text-slate-700">E-mail</span>
              <input
                type="email"
                autoComplete="username"
                value={email}
                onChange={(e) => {
                  setEmail(e.target.value);
                  setErro(null);
                }}
                className="campo"
                placeholder="voce@sualoja.com.br"
              />
            </label>

            <label className="block">
              <span className="mb-1 block text-sm font-medium text-slate-700">Senha</span>
              <span className="relative block">
                <input
                  type={verSenha ? 'text' : 'password'}
                  autoComplete="current-password"
                  value={senha}
                  onChange={(e) => {
                    setSenha(e.target.value);
                    setErro(null);
                  }}
                  className="campo pr-10"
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
            </label>

            {erro && (
              <p role="alert" className="flex items-start gap-2 rounded-lg bg-red-50 px-3 py-2.5 text-sm font-medium text-red-700">
                <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {erro}
              </p>
            )}

            <button
              type="submit"
              disabled={entrando}
              className="btn-primario w-full py-3"
            >
              {entrando ? <Loader2 className="h-4 w-4 animate-spin" /> : <LogIn className="h-4 w-4" />} {entrando ? 'Entrando…' : 'Entrar'}
            </button>
          </form>

          <InstalarApp jeito="login" />

          {contasDemo.length > 0 && (
            <div className="card mt-8 p-4">
              <p className="text-sm font-semibold text-slate-800">Lojas de demonstração</p>
              <p className="text-xs text-slate-600">
                Toque para preencher. Senha de todas: <code className="font-semibold">{senhaDemo}</code>. O administrador entra com a própria conta.
              </p>
              <ul className="mt-3 space-y-1">
                {contasDemo.map((u) => {
                  const loja = lojas.find((l) => l.id === u.lojaId);
                  return (
                    <li key={u.id}>
                      <button
                        type="button"
                        onClick={() => {
                          setEmail(u.email);
                          setSenha(senhaDemo!);
                          setErro(null);
                        }}
                        className="w-full rounded-lg px-2.5 py-2 text-left hover:bg-slate-100"
                      >
                        <span className="block text-sm font-medium text-slate-900">
                          {NOME_PERFIL[u.perfil]}
                          {loja ? ` · ${loja.nome}` : ''}
                        </span>
                        <span className="block truncate text-xs text-slate-600">
                          {u.email}
                          {!u.ativo ? ' (desativado)' : ''}
                        </span>
                      </button>
                    </li>
                  );
                })}
              </ul>
            </div>
          )}
        </div>
      </div>
    </div>
  );
};
