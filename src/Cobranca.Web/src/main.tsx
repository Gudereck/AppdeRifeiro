import React, { useCallback, useEffect, useRef, useState } from 'react';
import ReactDOM from 'react-dom/client';
import { AlertCircle, CheckCircle2, Loader2, X } from 'lucide-react';
import './index.css';
import { AdminPanel } from './components/AdminPanel';
import { LoginScreen } from './components/LoginScreen';
import { OwnerDashboard } from './components/OwnerDashboard';
import { PaymentDrawer } from './components/PaymentDrawer';
import { VendedorApp } from './components/VendedorApp';
import { ErroApi, hojeEmBrasilia, quandoPerderSessao, token } from './services/api';
import { registrarServiceWorker } from './services/instalar';
import { acoes, admin, carregar, Dados, entrar, lerSessao, LojaAdmin, Sessao } from './services/dados';
import type { Cliente, Loja, Parcela, Venda } from './types/domain';

type Aviso = { tipo: 'erro' | 'ok'; texto: string } | null;

const mensagem = (e: unknown) => (e instanceof ErroApi ? e.message : 'Algo deu errado. Tente de novo.');

function App() {
  const [hoje, setHoje] = useState(hojeEmBrasilia);
  // undefined = ainda conferindo o login guardado; null = precisa entrar
  const [sessao, setSessao] = useState<Sessao | null | undefined>(() => (token.ler() ? undefined : null));
  const [dados, setDados] = useState<Dados | null>(null);
  const [lojasAdmin, setLojasAdmin] = useState<LojaAdmin[] | null>(null);
  const [aviso, setAviso] = useState<Aviso>(null);
  const [selecao, setSelecao] = useState<{ parcela: Parcela; venda: Venda; cliente: Cliente } | null>(null);

  const sair = useCallback(() => {
    token.gravar(null);
    setSelecao(null);
    setDados(null);
    setLojasAdmin(null);
    setSessao(null);
  }, []);

  useEffect(() => quandoPerderSessao(sair), [sair]);

  // Abriu o app com um login guardado: confere se ainda vale.
  useEffect(() => {
    if (sessao !== undefined) return;
    lerSessao().then(setSessao).catch(() => sair());
  }, [sessao, sair]);

  const recarregar = useCallback(async () => {
    if (!sessao) return;
    try {
      // A situação da loja pode mudar (ex.: mensalidade atrasou), então a sessão também é relida.
      const nova = await lerSessao();
      if (nova.loja) setDados(await carregar({ ...nova, loja: nova.loja }));
      else setLojasAdmin(await admin.lojas()); // administrador do sistema
      setSessao(nova);
      setHoje(hojeEmBrasilia());
    } catch (e) {
      setAviso({ tipo: 'erro', texto: mensagem(e) });
    }
  }, [sessao]);

  // Carrega na entrada e quando o app volta a aparecer na tela (vendedor que deixou o celular no bolso).
  const carregou = useRef(false);
  useEffect(() => {
    if (!sessao || carregou.current) return;
    carregou.current = true;
    recarregar();
  }, [sessao, recarregar]);
  useEffect(() => {
    if (!sessao) carregou.current = false;
  }, [sessao]);
  useEffect(() => {
    const voltar = () => document.visibilityState === 'visible' && recarregar();
    document.addEventListener('visibilitychange', voltar);
    return () => document.removeEventListener('visibilitychange', voltar);
  }, [recarregar]);

  /** Faz a ação na API e recarrega. Devolve a mensagem de erro (ou null), para quem chamou mostrar no lugar certo. */
  const executar = useCallback(
    async (acao: () => Promise<unknown>, sucesso?: string): Promise<string | null> => {
      try {
        await acao();
        if (sucesso) setAviso({ tipo: 'ok', texto: sucesso });
        await recarregar();
        return null;
      } catch (e) {
        const texto = mensagem(e);
        setAviso({ tipo: 'erro', texto });
        await recarregar();
        return texto;
      }
    },
    [recarregar],
  );

  // Configurações da loja: a tela muda na hora e a API recebe depois de uma pausa na digitação.
  const espera = useRef<number>();
  const atualizarLoja = (parcial: Partial<Loja>) => {
    if (!sessao?.loja) return;
    const loja = { ...sessao.loja, ...parcial };
    setSessao({ ...sessao, loja });
    window.clearTimeout(espera.current);
    espera.current = window.setTimeout(() => executar(() => acoes.salvarConfiguracoes(loja)), 700);
  };

  if (sessao === null) {
    return (
      <LoginScreen
        onEntrar={async (email, senha) => {
          try {
            const r = await entrar(email, senha);
            token.gravar(r.token);
            setSessao(r.sessao);
            return null;
          } catch (e) {
            return mensagem(e);
          }
        }}
        onEsqueci={async (email) => {
          try {
            return { ok: true, mensagem: (await acoes.esqueciSenha(email)).mensagem };
          } catch (e) {
            return { ok: false, mensagem: mensagem(e) };
          }
        }}
        onRedefinir={async (codigo, novaSenha) => {
          try {
            await acoes.redefinirSenha(codigo, novaSenha);
            return null;
          } catch (e) {
            return mensagem(e);
          }
        }}
      />
    );
  }

  if (sessao === undefined) return <Carregando />;
  const { usuario, loja } = sessao;
  const avisoNaTela = aviso && <Faixa aviso={aviso} onFechar={() => setAviso(null)} />;

  // Administrador do sistema: só lojas e mensalidades.
  if (usuario.perfil === 'Admin') {
    if (lojasAdmin === null) return <Carregando />;
    return (
      <>
        <AdminPanel lojas={lojasAdmin} hoje={hoje} usuarioNome={usuario.nome} onSair={sair} executar={executar} />
        {avisoNaTela}
      </>
    );
  }

  if (dados === null || loja === null) return <Carregando />;

  const gaveta = (
    <PaymentDrawer
      aberto={selecao !== null}
      onFechar={() => setSelecao(null)}
      parcela={selecao?.parcela ?? null}
      venda={selecao?.venda ?? null}
      cliente={selecao?.cliente ?? null}
      loja={loja}
      hoje={hoje}
      modoOffline={false}
      onConfirmarPagamento={(parcelaId, valor) => executar(() => acoes.receber(parcelaId, valor), 'Pagamento registrado.')}
    />
  );
  const criarVenda = async (venda: Parameters<typeof acoes.criarVenda>[0]) => {
    const avisos = await acoes.criarVenda(venda);
    await recarregar();
    return avisos;
  };
  const abrirPagamento = (parcela: Parcela, venda: Venda, cliente: Cliente) => setSelecao({ parcela, venda, cliente });

  if (usuario.perfil === 'Vendedor') {
    return (
      <>
        <VendedorApp
          vendedor={usuario}
          loja={loja}
          clientes={dados.clientes}
          vendas={dados.vendas}
          produtos={dados.produtos}
          hoje={hoje}
          onAbrirPagamento={abrirPagamento}
          onCriarVenda={criarVenda}
          onCriarCliente={(c) => executar(() => acoes.criarCliente(c), 'Cliente cadastrado.')}
          onSair={sair}
        />
        {gaveta}
        {avisoNaTela}
      </>
    );
  }

  const produto = (id: string) => dados.produtos.find((p) => p.id === id)!;
  const usuarioPorId = (id: string) => dados.usuarios.find((u) => u.id === id)!;

  return (
    <>
      <OwnerDashboard
        loja={loja}
        usuarios={dados.usuarios}
        produtos={dados.produtos}
        clientes={dados.clientes}
        vendas={dados.vendas}
        hoje={hoje}
        usuarioNome={usuario.nome}
        onSair={sair}
        onAbrirPagamento={abrirPagamento}
        onCriarVenda={criarVenda}
        onAdicionarProduto={(nome, categoria, preco, estoque, fotoUrl, variacoes) =>
          executar(() => acoes.criarProduto(dados, nome, categoria, preco, estoque, fotoUrl, variacoes), 'Produto cadastrado.')
        }
        onVariacao={executar}
        onAjustarEstoque={(id, delta) => executar(() => acoes.ajustarEstoque(produto(id), delta))}
        onRegistrarAvaria={(id) => executar(() => acoes.registrarAvaria(id))}
        onAlternarAtivoProduto={(id) => executar(() => acoes.alternarProduto(produto(id)))}
        onAlterarPrecoProduto={(id, preco) => executar(() => acoes.alterarPreco(dados, id, preco))}
        onAlterarFotoProduto={(id, fotoUrl) => executar(() => acoes.alterarFoto(id, fotoUrl))}
        onAlternarAtivoUsuario={(id) => executar(() => acoes.alternarUsuario(usuarioPorId(id)))}
        onDefinirSenhaVendedor={(id, novaSenha) => executar(() => acoes.definirSenhaVendedor(id, novaSenha), 'Senha do vendedor definida.')}
        onCriarVendedor={(nome, email, senha) => executar(() => acoes.criarVendedor(nome, email, senha), 'Vendedor cadastrado.')}
        onAtualizarLoja={atualizarLoja}
      />
      {gaveta}
      {avisoNaTela}
    </>
  );
}

function Carregando() {
  return (
    <div className="flex min-h-screen items-center justify-center gap-2 bg-slate-50 text-slate-600">
      <Loader2 className="h-5 w-5 animate-spin" /> Carregando…
    </div>
  );
}

/** Aviso no rodapé: some sozinho quando é de sucesso. */
function Faixa({ aviso, onFechar }: { aviso: NonNullable<Aviso>; onFechar: () => void }) {
  useEffect(() => {
    if (aviso.tipo !== 'ok') return;
    const t = window.setTimeout(onFechar, 3000);
    return () => window.clearTimeout(t);
  }, [aviso, onFechar]);
  const erro = aviso.tipo === 'erro';
  return (
    <div className="fixed inset-x-0 bottom-20 z-[60] flex justify-center px-4 md:bottom-6" role={erro ? 'alert' : 'status'}>
      <div
        className={`flex max-w-md items-start gap-2 rounded-xl px-4 py-3 text-sm font-medium shadow-modal ${
          erro ? 'bg-red-700 text-white' : 'bg-emerald-700 text-white'
        }`}
      >
        {erro ? <AlertCircle className="mt-0.5 h-4 w-4 shrink-0" /> : <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" />}
        <span className="flex-1">{aviso.texto}</span>
        <button type="button" onClick={onFechar} aria-label="Fechar aviso" className="-mr-1 rounded p-0.5 hover:bg-white/15">
          <X className="h-4 w-4" />
        </button>
      </div>
    </div>
  );
}

registrarServiceWorker();

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>,
);
