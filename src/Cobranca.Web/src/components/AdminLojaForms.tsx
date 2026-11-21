import React, { useState } from 'react';
import { AlertCircle, Check, CheckCircle2, Copy, Loader2 } from 'lucide-react';
import { admin, LojaAdmin } from '../services/dados';
import { ErroApi } from '../services/api';
import { formatarDataCurta, formatarMoeda } from '../services/calculadoraParcelas';
import { Campo, classeCampo, Folha } from './Folha';

const paraNumero = (s: string) => Number(s.trim().replace(/\./g, '').replace(',', '.'));
const digitos = (s: string) => s.replace(/\D/g, '');
const somarDias = (iso: string, dias: number) => {
  const [a, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(a, m - 1, d + dias)).toISOString().slice(0, 10);
};

/** Mostra o documento formatado enquanto digita: 000.000.000-00 (CPF) ou 00.000.000/0000-00 (CNPJ). */
export function formatarDocumento(valor: string) {
  const d = digitos(valor).slice(0, 14);
  if (d.length <= 11)
    return d.replace(/(\d{3})(\d)/, '$1.$2').replace(/(\d{3})(\d)/, '$1.$2').replace(/(\d{3})(\d{1,2})$/, '$1-$2');
  return d.replace(/(\d{2})(\d)/, '$1.$2').replace(/(\d{3})(\d)/, '$1.$2').replace(/(\d{3})(\d)/, '$1/$2').replace(/(\d{4})(\d{1,2})$/, '$1-$2');
}

const mensagem = (e: unknown) => (e instanceof ErroApi ? e.message : 'Não foi possível salvar. Tente de novo.');

function Erro({ texto }: { texto: string | null }) {
  if (!texto) return null;
  return (
    <p role="alert" className="flex items-start gap-2 rounded-lg bg-red-50 px-3 py-2.5 text-sm font-medium text-red-700">
      <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> {texto}
    </p>
  );
}

function Secao({ titulo, children }: { titulo: string; children: React.ReactNode }) {
  return (
    <fieldset className="space-y-3">
      <legend className="mb-1 text-xs font-bold uppercase tracking-wide text-emerald-700">{titulo}</legend>
      {children}
    </fieldset>
  );
}

/** Nova loja com o dono e o plano. Ao criar, mostra os dados de acesso para passar ao dono. */
export function NovaLojaForm({ hoje, onCriada, onFechar }: { hoje: string; onCriada: (nome: string) => void; onFechar: () => void }) {
  const [f, setF] = useState({
    nomeFantasia: '', documento: '', telefone: '', cidade: '', uf: '',
    donoNome: '', donoEmail: '', donoSenha: '',
    valor: '', diasTeste: '30', diaVencimento: String(Math.min(Number(hoje.slice(8, 10)), 28)),
  });
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);
  const [criada, setCriada] = useState<{ loja: LojaAdmin; donoEmail: string; senhaGerada: string | null } | null>(null);

  const campo = (k: keyof typeof f, formatar?: (v: string) => string) => ({
    value: f[k],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) => {
      setF((x) => ({ ...x, [k]: formatar ? formatar(e.target.value) : e.target.value }));
      setErro(null);
    },
  });

  const salvar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (salvando) return;
    const doc = digitos(f.documento);
    const valor = f.valor.trim() === '' ? 0 : paraNumero(f.valor);
    const dias = Number(f.diasTeste);
    const dia = Number(f.diaVencimento);
    if (!f.nomeFantasia.trim()) return setErro('Informe o nome da loja.');
    if (doc.length !== 11 && doc.length !== 14) return setErro('O documento é um CPF (11 números) ou um CNPJ (14 números).');
    if (!f.cidade.trim() || f.uf.trim().length !== 2) return setErro('Informe a cidade e a sigla do estado (ex.: SP).');
    if (!f.donoNome.trim() || !f.donoEmail.includes('@')) return setErro('Informe o nome e o e-mail do dono.');
    if (f.donoSenha && f.donoSenha.length < 8) return setErro('A senha precisa ter pelo menos 8 caracteres (ou deixe vazio para gerar).');
    if (isNaN(valor) || valor < 0) return setErro('Valor da mensalidade inválido. Exemplo: 149,90');
    if (!Number.isInteger(dias) || dias < 0 || dias > 365) return setErro('Dias de teste: de 0 a 365.');
    if (!Number.isInteger(dia) || dia < 1 || dia > 28) return setErro('Dia de vencimento: de 1 a 28.');

    setSalvando(true);
    try {
      const r = await admin.criarLoja({
        nomeFantasia: f.nomeFantasia.trim(), documento: doc, cidade: f.cidade.trim(), uf: f.uf.trim().toUpperCase(),
        telefone: f.telefone.trim() || undefined, donoNome: f.donoNome.trim(), donoEmail: f.donoEmail.trim(),
        donoSenha: f.donoSenha || undefined, valorMensal: Math.round(valor * 100) / 100, diasTeste: dias, diaVencimento: dia,
      });
      setCriada(r);
      onCriada(r.loja.nomeFantasia);
    } catch (x) {
      setErro(mensagem(x));
    } finally {
      setSalvando(false);
    }
  };

  if (criada) return <AcessoDoDono criada={criada} senhaInformada={!criada.senhaGerada} onFechar={onFechar} />;

  const fimTeste = Number(f.diasTeste) >= 0 ? somarDias(hoje, Number(f.diasTeste) || 0) : null;
  return (
    <Folha titulo="Nova loja" subtitulo="A loja, o dono (primeiro acesso) e a mensalidade." onFechar={onFechar} largura="max-w-xl" fecharAoClicarFora={false}>
      <form onSubmit={salvar} className="space-y-6 px-5 py-5" noValidate>
        <Secao titulo="Loja">
          <Campo rotulo="Nome da loja"><input {...campo('nomeFantasia')} className={classeCampo} placeholder="Casa & Conforto" /></Campo>
          <div className="grid grid-cols-2 gap-3">
            <Campo rotulo="CPF ou CNPJ"><input {...campo('documento', formatarDocumento)} inputMode="numeric" className={classeCampo} /></Campo>
            <Campo rotulo="Telefone (opcional)"><input {...campo('telefone')} type="tel" inputMode="tel" className={classeCampo} /></Campo>
          </div>
          <div className="grid grid-cols-4 gap-3">
            <Campo rotulo="Cidade" className="col-span-3"><input {...campo('cidade')} className={classeCampo} /></Campo>
            <Campo rotulo="UF"><input {...campo('uf')} maxLength={2} className={`${classeCampo} uppercase`} /></Campo>
          </div>
        </Secao>

        <Secao titulo="Dono">
          <Campo rotulo="Nome"><input {...campo('donoNome')} autoComplete="off" className={classeCampo} /></Campo>
          <Campo rotulo="E-mail" dica="É o login dele no sistema."><input {...campo('donoEmail')} type="email" autoComplete="off" className={classeCampo} /></Campo>
          <Campo rotulo="Senha inicial (opcional)" dica="Deixe vazio para o sistema gerar uma. O dono pode trocar depois em Minha conta.">
            <input {...campo('donoSenha')} type="text" autoComplete="new-password" className={classeCampo} placeholder="Gerar automaticamente" />
          </Campo>
        </Secao>

        <Secao titulo="Mensalidade">
          <div className="grid grid-cols-3 gap-3">
            <Campo rotulo="Valor (R$)" dica="Vazio ou 0: grátis."><input {...campo('valor')} inputMode="decimal" className={`${classeCampo} tabular-nums`} placeholder="149,90" /></Campo>
            <Campo rotulo="Dias de teste"><input {...campo('diasTeste')} inputMode="numeric" className={`${classeCampo} tabular-nums`} /></Campo>
            <Campo rotulo="Vence todo dia"><input {...campo('diaVencimento')} inputMode="numeric" className={`${classeCampo} tabular-nums`} /></Campo>
          </div>
          {fimTeste && (
            <p className="text-sm text-slate-600">
              Teste até {formatarDataCurta(fimTeste)}. Depois, a primeira mensalidade vence no dia {f.diaVencimento || '…'}.
            </p>
          )}
        </Secao>

        <Erro texto={erro} />
        <div className="flex gap-3">
          <button type="button" onClick={onFechar} className="btn-tactile flex-1 rounded-xl border border-slate-300 py-3 text-sm font-semibold text-slate-700 hover:bg-slate-50">
            Cancelar
          </button>
          <button type="submit" disabled={salvando} className="btn-tactile inline-flex flex-[2] items-center justify-center gap-2 rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-70">
            {salvando && <Loader2 className="h-4 w-4 animate-spin" />}
            {salvando ? 'Criando…' : 'Criar loja'}
          </button>
        </div>
      </form>
    </Folha>
  );
}

async function copiarTexto(texto: string) {
  try {
    await navigator.clipboard.writeText(texto);
  } catch {
    // Sem HTTPS o navegador não libera a área de transferência: copia pelo jeito antigo.
    const t = document.createElement('textarea');
    t.value = texto;
    document.body.appendChild(t);
    t.select();
    document.execCommand('copy');
    t.remove();
  }
}

/** Senha nova do dono (esqueceu e o e-mail não chegou). Confirma antes, porque a senha atual deixa de valer. */
export function SenhaNovaDono({ loja, onFechar }: { loja: LojaAdmin; onFechar: () => void }) {
  const [gerada, setGerada] = useState<{ email: string; senha: string } | null>(null);
  const [erro, setErro] = useState<string | null>(null);
  const [gerando, setGerando] = useState(false);
  const [copiado, setCopiado] = useState(false);

  const gerar = async () => {
    setGerando(true);
    try {
      setGerada(await admin.senhaNovaDono(loja.id));
    } catch (x) {
      setErro(mensagem(x));
    } finally {
      setGerando(false);
    }
  };

  const texto = gerada
    ? `Olá! Sua senha do RotaCred foi trocada.\nAcesse: ${window.location.origin}\nE-mail: ${gerada.email}\nSenha: ${gerada.senha}\nDepois de entrar, troque a senha em "Minha conta".`
    : '';

  return (
    <Folha titulo="Senha nova do dono" subtitulo={loja.nomeFantasia} onFechar={onFechar} largura="max-w-md" fecharAoClicarFora={false}>
      <div className="space-y-4 p-5">
        {gerada ? (
          <>
            <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 text-sm">
              <p className="text-slate-600">Login</p>
              <p className="font-semibold text-slate-900">{gerada.email}</p>
              <p className="mt-3 text-slate-600">Senha nova</p>
              <p className="font-mono text-lg font-bold tracking-wider text-slate-900">{gerada.senha}</p>
              <p className="mt-2 text-xs font-medium text-amber-800">Anote ou copie agora: esta senha não aparece de novo.</p>
            </div>
            <button type="button" onClick={async () => { await copiarTexto(texto); setCopiado(true); }} className="btn-tactile inline-flex w-full items-center justify-center gap-2 rounded-xl border border-slate-300 py-3 text-sm font-semibold text-slate-700 hover:bg-slate-50">
              {copiado ? <Check className="h-4 w-4 text-emerald-600" /> : <Copy className="h-4 w-4" />}
              {copiado ? 'Copiado: cole no WhatsApp do dono' : 'Copiar mensagem para o dono'}
            </button>
            <button type="button" onClick={onFechar} className="btn-tactile w-full rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700">
              Pronto
            </button>
          </>
        ) : (
          <>
            <p className="text-sm text-slate-700">
              O sistema vai gerar uma senha nova para <strong>{loja.donoNome ?? 'o dono'}</strong> ({loja.donoEmail}). A senha atual deixa
              de valer na hora.
            </p>
            <Erro texto={erro} />
            <div className="flex gap-3">
              <button type="button" onClick={onFechar} className="btn-tactile flex-1 rounded-xl border border-slate-300 py-3 text-sm font-semibold text-slate-700 hover:bg-slate-50">
                Cancelar
              </button>
              <button type="button" onClick={gerar} disabled={gerando} className="btn-tactile inline-flex flex-[2] items-center justify-center gap-2 rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-70">
                {gerando && <Loader2 className="h-4 w-4 animate-spin" />}
                {gerando ? 'Gerando…' : 'Gerar senha nova'}
              </button>
            </div>
          </>
        )}
      </div>
    </Folha>
  );
}

/** Depois de criar: os dados de acesso para mandar ao dono. A senha gerada não aparece de novo. */
function AcessoDoDono(props: { criada: { loja: LojaAdmin; donoEmail: string; senhaGerada: string | null }; senhaInformada: boolean; onFechar: () => void }) {
  const { loja, donoEmail, senhaGerada } = props.criada;
  const [copiado, setCopiado] = useState(false);
  const texto =
    `Olá! Sua loja ${loja.nomeFantasia} já está no RotaCred.\n` +
    `Acesse: ${window.location.origin}\n` +
    `E-mail: ${donoEmail}\n` +
    (senhaGerada ? `Senha: ${senhaGerada}\n` : '') +
    `Depois de entrar, troque a senha em "Minha conta".`;

  const copiar = async () => {
    await copiarTexto(texto);
    setCopiado(true);
  };

  return (
    <Folha titulo="Loja criada" onFechar={props.onFechar} largura="max-w-md" fecharAoClicarFora={false}>
      <div className="space-y-4 p-5">
        <p className="flex items-center gap-2 font-semibold text-emerald-700">
          <CheckCircle2 className="h-5 w-5" /> {loja.nomeFantasia} está pronta
          {loja.valorMensal > 0 ? ` (${formatarMoeda(loja.valorMensal)} por mês)` : ' (grátis)'}.
        </p>
        <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 text-sm">
          <p className="text-slate-600">Login do dono</p>
          <p className="font-semibold text-slate-900">{donoEmail}</p>
          {senhaGerada ? (
            <>
              <p className="mt-3 text-slate-600">Senha</p>
              <p className="font-mono text-lg font-bold tracking-wider text-slate-900">{senhaGerada}</p>
              <p className="mt-2 text-xs font-medium text-amber-800">Anote ou copie agora: esta senha não aparece de novo.</p>
            </>
          ) : (
            <p className="mt-3 text-slate-600">Senha: a que você digitou.</p>
          )}
        </div>
        <button type="button" onClick={copiar} className="btn-tactile inline-flex w-full items-center justify-center gap-2 rounded-xl border border-slate-300 py-3 text-sm font-semibold text-slate-700 hover:bg-slate-50">
          {copiado ? <Check className="h-4 w-4 text-emerald-600" /> : <Copy className="h-4 w-4" />}
          {copiado ? 'Copiado: cole no WhatsApp do dono' : 'Copiar mensagem para o dono'}
        </button>
        <button type="button" onClick={props.onFechar} className="btn-tactile w-full rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700">
          Pronto
        </button>
      </div>
    </Folha>
  );
}

/** Corrigir os dados da loja e o nome ou e-mail (login) do dono. */
export function EditarLojaForm({ loja, onSalvo, onFechar }: { loja: LojaAdmin; onSalvo: () => void; onFechar: () => void }) {
  const [f, setF] = useState({
    nomeFantasia: loja.nomeFantasia, documento: formatarDocumento(loja.documento), telefone: loja.telefone ?? '',
    cidade: loja.cidade, uf: loja.uf, donoNome: loja.donoNome ?? '', donoEmail: loja.donoEmail ?? '',
  });
  const [erro, setErro] = useState<string | null>(null);
  const [salvando, setSalvando] = useState(false);

  const campo = (k: keyof typeof f, formatar?: (v: string) => string) => ({
    value: f[k],
    onChange: (e: React.ChangeEvent<HTMLInputElement>) => {
      setF((x) => ({ ...x, [k]: formatar ? formatar(e.target.value) : e.target.value }));
      setErro(null);
    },
  });

  const salvar = async (e: React.FormEvent) => {
    e.preventDefault();
    if (salvando) return;
    const doc = digitos(f.documento);
    if (!f.nomeFantasia.trim()) return setErro('Informe o nome da loja.');
    if (doc.length !== 11 && doc.length !== 14) return setErro('O documento é um CPF (11 números) ou um CNPJ (14 números).');
    if (!f.cidade.trim() || f.uf.trim().length !== 2) return setErro('Informe a cidade e a sigla do estado (ex.: SP).');
    if (loja.donoId && (!f.donoNome.trim() || !f.donoEmail.includes('@'))) return setErro('Informe o nome e o e-mail do dono.');

    setSalvando(true);
    try {
      await admin.editarLoja(loja.id, {
        nomeFantasia: f.nomeFantasia.trim(), documento: doc, cidade: f.cidade.trim(), uf: f.uf.trim().toUpperCase(),
        telefone: f.telefone.trim() || undefined,
      });
      if (loja.donoId && (f.donoNome.trim() !== loja.donoNome || f.donoEmail.trim().toLowerCase() !== loja.donoEmail))
        await admin.editarDono(loja.id, f.donoNome.trim(), f.donoEmail.trim());
      onSalvo();
      onFechar();
    } catch (x) {
      setErro(mensagem(x));
    } finally {
      setSalvando(false);
    }
  };

  return (
    <Folha titulo="Editar dados" subtitulo={loja.nomeFantasia} onFechar={onFechar} largura="max-w-xl">
      <form onSubmit={salvar} className="space-y-6 px-5 py-5" noValidate>
        <Secao titulo="Loja">
          <Campo rotulo="Nome da loja"><input {...campo('nomeFantasia')} className={classeCampo} /></Campo>
          <div className="grid grid-cols-2 gap-3">
            <Campo rotulo="CPF ou CNPJ"><input {...campo('documento', formatarDocumento)} inputMode="numeric" className={classeCampo} /></Campo>
            <Campo rotulo="Telefone (opcional)"><input {...campo('telefone')} type="tel" inputMode="tel" className={classeCampo} /></Campo>
          </div>
          <div className="grid grid-cols-4 gap-3">
            <Campo rotulo="Cidade" className="col-span-3"><input {...campo('cidade')} className={classeCampo} /></Campo>
            <Campo rotulo="UF"><input {...campo('uf')} maxLength={2} className={`${classeCampo} uppercase`} /></Campo>
          </div>
        </Secao>
        {loja.donoId && (
          <Secao titulo="Dono">
            <Campo rotulo="Nome"><input {...campo('donoNome')} autoComplete="off" className={classeCampo} /></Campo>
            <Campo rotulo="E-mail" dica="É o login dele. A senha continua a mesma.">
              <input {...campo('donoEmail')} type="email" autoComplete="off" className={classeCampo} />
            </Campo>
          </Secao>
        )}
        <Erro texto={erro} />
        <div className="flex gap-3">
          <button type="button" onClick={onFechar} className="btn-tactile flex-1 rounded-xl border border-slate-300 py-3 text-sm font-semibold text-slate-700 hover:bg-slate-50">
            Cancelar
          </button>
          <button type="submit" disabled={salvando} className="btn-tactile inline-flex flex-[2] items-center justify-center gap-2 rounded-xl bg-emerald-600 py-3 text-sm font-semibold text-white hover:bg-emerald-700 disabled:opacity-70">
            {salvando && <Loader2 className="h-4 w-4 animate-spin" />}
            {salvando ? 'Salvando…' : 'Salvar'}
          </button>
        </div>
      </form>
    </Folha>
  );
}
