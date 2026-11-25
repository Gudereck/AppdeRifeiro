import React, { useCallback, useEffect, useState } from 'react';
import ReactDOM from 'react-dom/client';
import { AlertCircle, CheckCircle2, LogOut, RefreshCw, X } from 'lucide-react';
import './index.css';
import { registrarServiceWorker } from './services/instalar';
import { AdminPanel, type LojaNova } from './components/AdminPanel';
import { LoginScreen } from './components/LoginScreen';
import { OwnerDashboard } from './components/OwnerDashboard';
import { PaymentDrawer } from './components/PaymentDrawer';
import { VendedorApp } from './components/VendedorApp';
import type { ClienteNovo, PedidoVenda } from './components/NovaVenda';
import type { DadosAcerto } from './components/TelaAcerto';
import { loginNaApi, sairDaApi, usuarioDoToken, type UsuarioDaApi } from './services/api';
import * as api from './services/dados';
import { ErroSessao, type DadosAdmin, type DadosLoja } from './services/dados';
// A demonstração (contas e dados de exemplo) só existe em desenvolvimento: na versão de produção
// DEMO_DISPONIVEL é false e services/demo.ts nem entra no pacote (é carregado só quando usado).
import { DEMO_DISPONIVEL, emDemo, sairDemo, sessaoDemo } from './services/sessaoDemo';
import type { Cliente, FormaPagamento, Loja, Parcela, Usuario, Venda } from './types/domain';

// Tudo vem da API (src/Cobranca.Api/Telas). Cada ação chama a API e, em seguida, recarrega os dados da tela.

type Estado =
  | { tipo: 'carregando' }
  | { tipo: 'erro'; mensagem: string }
  | { tipo: 'loja'; dados: DadosLoja }
  | { tipo: 'admin'; dados: DadosAdmin };

type Aviso = { tipo: 'erro' | 'ok'; texto: string; fixo?: boolean };

const CHAVE_MODO_RUA = 'rotacred.modoRua';

type ContasDemo = { usuarios: Usuario[]; lojas: Loja[]; senha: string };

function App() {
  const [sessao, setSessao] = useState<UsuarioDaApi | null>(() => usuarioDoToken() ?? sessaoDemo());
  // Atalhos de contas de exemplo na tela de login: só em desenvolvimento
  const [contasDemo, setContasDemo] = useState<ContasDemo | null>(null);
  useEffect(() => {
    if (DEMO_DISPONIVEL) void import('./services/demo').then((d) => setContasDemo(d.contasDemo()));
  }, []);
  const [estado, setEstado] = useState<Estado>({ tipo: 'carregando' });
  const [selecao, setSelecao] = useState<{ parcela: Parcela; venda: Venda; cliente: Cliente } | null>(null);
  const [aviso, setAviso] = useState<Aviso | null>(null);
  // O dono pode alternar entre o painel da loja e a "rua" (vender e cobrar os clientes dele).
  // Fica lembrado nesta aba do navegador, para recarregar a página sem perder o lugar.
  const [modoRua, setModoRua] = useState(() => {
    try {
      return sessionStorage.getItem(CHAVE_MODO_RUA) === '1';
    } catch {
      return false;
    }
  });
  const trocarModoRua = (naRua: boolean) => {
    setModoRua(naRua);
    setSelecao(null);
    try {
      if (naRua) sessionStorage.setItem(CHAVE_MODO_RUA, '1');
      else sessionStorage.removeItem(CHAVE_MODO_RUA);
    } catch {
      /* navegação privada: só não lembra */
    }
  };

  const sair = useCallback(() => {
    sairDaApi();
    sairDemo();
    setSelecao(null);
    setSessao(null);
    setEstado({ tipo: 'carregando' });
    setModoRua(false);
    try {
      sessionStorage.removeItem(CHAVE_MODO_RUA);
    } catch {
      /* navegação privada */
    }
  }, []);

  const recarregar = useCallback(async () => {
    if (!sessao) return;
    try {
      if (sessao.perfil === 'Admin') setEstado({ tipo: 'admin', dados: await api.carregarDadosAdmin() });
      else setEstado({ tipo: 'loja', dados: await api.carregarDadosLoja() });
    } catch (e) {
      if (e instanceof ErroSessao) return sair();
      const mensagem = (e as Error).message;
      // Se já tem dados na tela, só avisa; se não, mostra a tela de erro
      setEstado((atual) => (atual.tipo === 'loja' || atual.tipo === 'admin' ? atual : { tipo: 'erro', mensagem }));
      setAviso({ tipo: 'erro', texto: mensagem });
    }
  }, [sessao, sair]);

  useEffect(() => {
    void recarregar();
  }, [recarregar]);

  // Avisos somem sozinhos (menos os que a pessoa precisa anotar)
  useEffect(() => {
    if (!aviso || aviso.fixo) return;
    const t = setTimeout(() => setAviso(null), 5000);
    return () => clearTimeout(t);
  }, [aviso]);

  /** Executa uma ação na API, recarrega e avisa se der erro. Repassa o erro para quem quiser mostrar na própria tela. */
  const executar = useCallback(
    async <T,>(acao: () => Promise<T>, sucesso?: string): Promise<T> => {
      try {
        const r = await acao();
        void recarregar();
        if (sucesso) setAviso({ tipo: 'ok', texto: sucesso });
        return r;
      } catch (e) {
        if (e instanceof ErroSessao) sair();
        throw e;
      }
    },
    [recarregar, sair],
  );
  /** Igual a executar, mas o aviso de erro é mostrado aqui (para telas que não mostram erro próprio). */
  const executarComAviso = (acao: () => Promise<unknown>, sucesso?: string) =>
    void executar(acao, sucesso).catch((e) => setAviso({ tipo: 'erro', texto: (e as Error).message }));

  const entrar = async (email: string, senha: string): Promise<string | null> => {
    const r = await loginNaApi(email.trim(), senha);
    if (!r.ok) {
      // Só em desenvolvimento: sem servidor e com uma conta de exemplo, entra no modo demonstração
      // (dados no navegador, nada é salvo). Em produção esta parte não existe.
      if (!DEMO_DISPONIVEL) return r.erro;
      const semServidor = r.erro.startsWith('Não foi possível falar com o servidor');
      const contaDeExemplo = contasDemo?.usuarios.some((u) => u.email.toLowerCase() === email.trim().toLowerCase());
      if (!semServidor || !contaDeExemplo) return r.erro;
      const naDemo = (await import('./services/demo')).entrarDemo(email, senha);
      if (typeof naDemo === 'string') return naDemo;
      setEstado({ tipo: 'carregando' });
      setSessao(naDemo);
      setAviso({ tipo: 'ok', texto: 'Servidor desligado: você entrou no modo demonstração. Nada do que fizer aqui é salvo.' });
      return null;
    }
    setEstado({ tipo: 'carregando' });
    setSessao(r.usuario);
    return null;
  };

  // ---------------------------------------------------------------- Telas

  if (!sessao) {
    return (
      <LoginScreen
        usuarios={contasDemo?.usuarios ?? []}
        lojas={contasDemo?.lojas ?? []}
        onEntrar={entrar}
        senhaDemo={contasDemo?.senha}
      />
    );
  }

  const avisoNaTela = (
    <>
      {DEMO_DISPONIVEL && emDemo() && <SeloDemo />}
      {aviso && <AvisoFlutuante aviso={aviso} onFechar={() => setAviso(null)} />}
    </>
  );

  if (estado.tipo === 'carregando') return <TelaEspera texto="Carregando…" />;
  if (estado.tipo === 'erro')
    return (
      <TelaEspera texto={estado.mensagem} erro>
        <div className="mt-5 flex gap-2">
          <button type="button" onClick={() => void recarregar()} className="btn-primario">
            <RefreshCw className="h-4 w-4" /> Tentar de novo
          </button>
          <button type="button" onClick={sair} className="btn-secundario">
            <LogOut className="h-4 w-4" /> Sair
          </button>
        </div>
      </TelaEspera>
    );

  // ---------------------------------------------------------------- Administrador
  if (estado.tipo === 'admin') {
    const { dados } = estado;
    const atualizarLoja = (lojaId: string, parcial: Partial<Loja>) => {
      if ('ultimoPagamentoMensalidade' in parcial)
        return executarComAviso(() => api.registrarPagamentoLoja(lojaId), 'Pagamento da mensalidade registrado.');
      if (parcial.statusAssinatura)
        return executarComAviso(() => api.mudarSituacaoLoja(lojaId, parcial.statusAssinatura!), 'Situação da loja atualizada.');
    };
    const criarLoja = (d: LojaNova) =>
      executar(() => api.criarLoja(d))
        .then((r) =>
          setAviso({
            tipo: 'ok',
            fixo: true,
            texto: `Loja criada. Entregue ao dono o acesso: ${r.donoEmail} · senha provisória ${r.senhaTemporaria}`,
          }),
        )
        .catch((e) => setAviso({ tipo: 'erro', texto: (e as Error).message }));
    return (
      <>
        <AdminPanel
          lojas={dados.lojas}
          usuarios={dados.usuarios}
          hoje={dados.hoje}
          usuarioNome={sessao.email}
          onSair={sair}
          onAtualizarLoja={atualizarLoja}
          onCriarLoja={criarLoja}
        />
        {avisoNaTela}
      </>
    );
  }

  // ---------------------------------------------------------------- Loja (dono e vendedor)
  const { dados } = estado;
  const usuario = dados.usuarios.find((u) => u.id === sessao.id);
  if (!usuario) return <TelaEspera texto="Sua conta não foi encontrada nesta loja." erro />;
  const { loja, hoje } = dados;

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
      onConfirmarPagamento={(parcelaId: string, valor: number, forma: FormaPagamento, fotoReciboUrl?: string) => {
        const parcela = selecao?.parcela;
        setSelecao(null);
        if (parcela?.id === parcelaId) executarComAviso(() => api.receber(parcela, valor, forma, fotoReciboUrl), 'Pagamento registrado.');
      }}
    />
  );
  const abrirPagamento = (parcela: Parcela, venda: Venda, cliente: Cliente) => setSelecao({ parcela, venda, cliente });

  // Vender, cadastrar cliente e acertar: valem para o vendedor e para o dono na rua.
  // O cliente cadastrado entra na carteira de quem cadastrou (RN-16); a mercadoria sai do
  // estoque do vendedor ou, quando é o dono, do depósito (a API decide pelo perfil).
  const cadastrarCliente = (c: ClienteNovo) => executar(() => api.criarCliente(c));
  const criarVenda = (p: PedidoVenda) =>
    executar(() =>
      api.criarVenda({
        modalidade: p.modalidade,
        clienteId: p.clienteId,
        itens: p.itens.map((i) => ({ variacaoId: i.variacao.id, quantidade: i.quantidade })),
        entrada: p.entrada,
        frequencia: p.frequencia,
        quantidadeParcelas: p.quantidadeParcelas,
        primeiroVencimento: p.primeiroVencimento,
        previsaoAcerto: p.previsaoAcerto,
      }),
    );
  const realizarAcerto = (vendaId: string, d: DadosAcerto) => executar(() => api.acertar(vendaId, d));

  const naRua = usuario.perfil === 'Vendedor' || modoRua;
  if (naRua) {
    const ehDono = usuario.perfil === 'Dono';
    // O dono na rua vê só a carteira dele (os clientes que ele mesmo atende) e a rota dela.
    const clientes = ehDono ? dados.clientes.filter((c) => c.vendedorId === usuario.id) : dados.clientes;
    const idsClientes = new Set(clientes.map((c) => c.id));
    const vendas = ehDono ? dados.vendas.filter((v) => idsClientes.has(v.clienteId)) : dados.vendas;
    // O dono vende do depósito: é esse o estoque "com você" na tela da rua.
    const produtos = ehDono
      ? dados.produtos.map((p) => ({
          ...p,
          estoque: p.estoqueDeposito ?? p.estoque,
          estoqueDeposito: undefined,
          variacoes: p.variacoes.map((v) => ({ ...v, estoque: v.estoqueDeposito ?? v.estoque, estoqueDeposito: undefined })),
        }))
      : dados.produtos;
    return (
      <>
        <VendedorApp
          key={ehDono ? 'dono-na-rua' : 'vendedor'}
          vendedor={usuario}
          loja={loja}
          clientes={clientes}
          vendas={vendas}
          produtos={produtos}
          hoje={hoje}
          onAbrirPagamento={abrirPagamento}
          onCadastrarCliente={cadastrarCliente}
          onCriarVenda={criarVenda}
          onRealizarAcerto={realizarAcerto}
          onSair={sair}
          onVoltarGestao={ehDono ? () => trocarModoRua(false) : undefined}
        />
        {gaveta}
        {avisoNaTela}
      </>
    );
  }

  const acharProduto = (id: string) => dados.produtos.find((p) => p.id === id);
  const acharUsuario = (id: string) => dados.usuarios.find((u: Usuario) => u.id === id);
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
        onIrParaRua={() => trocarModoRua(true)}
        onAbrirPagamento={abrirPagamento}
        onAdicionarProduto={(nome, categoria, preco, estoque, fotoUrl) =>
          executarComAviso(() => api.criarProduto({ nome, categoria, preco, estoque, fotoUrl }), 'Produto adicionado.')
        }
        onAjustarEstoque={(id, delta) => executarComAviso(() => api.ajustarEstoque(id, delta))}
        onRegistrarAvaria={(id) => executarComAviso(() => api.registrarAvaria(id))}
        onAlternarAtivoProduto={(id) => executarComAviso(() => api.mudarAtivoProduto(id, !acharProduto(id)?.ativo))}
        onAlterarPrecoProduto={(id, preco) => executarComAviso(() => api.mudarPreco(id, preco), 'Preço alterado.')}
        onAlterarFotoProduto={(id, fotoUrl) => executarComAviso(() => api.mudarFoto(id, fotoUrl))}
        acoesVariacao={{
          onAdicionar: (produtoId, v) => executarComAviso(() => api.adicionarVariacao(produtoId, v), 'Cor/tamanho adicionado.'),
          onAjustarEstoque: (id, delta) => executarComAviso(() => api.ajustarEstoqueVariacao(id, delta)),
          onRegistrarAvaria: (id) => executarComAviso(() => api.registrarAvariaVariacao(id)),
          onAlternarAtivo: (v) => executarComAviso(() => api.mudarAtivoVariacao(v.id, !v.ativo)),
        }}
        onAlternarAtivoUsuario={(id) => executarComAviso(() => api.mudarAtivoUsuario(id, !acharUsuario(id)?.ativo))}
        onAtualizarLoja={(parcial) =>
          executarComAviso(() =>
            api.configurarLoja({
              multaEJurosAtivos: parcial.multaEJurosAtivos,
              percentualMulta: parcial.percentualMulta,
              percentualJurosMensal: parcial.percentualJurosMensal,
              minutosPorVisita: parcial.minutosPorVisita,
            }),
          )
        }
      />
      {gaveta}
      {avisoNaTela}
    </>
  );
}

function TelaEspera({ texto, erro, children }: { texto: string; erro?: boolean; children?: React.ReactNode }) {
  return (
    <div className="flex min-h-screen flex-col items-center justify-center px-6 text-center">
      {erro ? (
        <AlertCircle className="h-10 w-10 text-red-500" />
      ) : (
        <span className="h-8 w-8 animate-spin rounded-full border-4 border-emerald-200 border-t-emerald-600" aria-hidden />
      )}
      <p className={`mt-4 max-w-sm font-semibold ${erro ? 'text-slate-900' : 'text-slate-600'}`} role={erro ? 'alert' : 'status'}>
        {texto}
      </p>
      {children}
    </div>
  );
}

/** Lembrete fixo de que nada está sendo salvo. */
function SeloDemo() {
  return (
    <div className="pointer-events-none fixed left-1/2 top-2 z-[60] -translate-x-1/2">
      <span className="rounded-full bg-amber-400 px-3 py-1 text-xs font-bold text-amber-950 shadow-md ring-1 ring-amber-500">
        Modo demonstração · nada é salvo
      </span>
    </div>
  );
}

function AvisoFlutuante({ aviso, onFechar }: { aviso: Aviso; onFechar: () => void }) {
  const Icone = aviso.tipo === 'erro' ? AlertCircle : CheckCircle2;
  return (
    <div className="pointer-events-none fixed inset-x-0 bottom-24 z-[60] flex justify-center px-4 md:bottom-6">
      <div
        role={aviso.tipo === 'erro' ? 'alert' : 'status'}
        className={`animate-sonner-toast pointer-events-auto flex max-w-lg items-start gap-3 rounded-2xl px-4 py-3 text-sm font-medium shadow-lg ${
          aviso.tipo === 'erro' ? 'bg-red-600 text-white' : 'bg-slate-900 text-white'
        }`}
      >
        <Icone className="mt-0.5 h-4 w-4 shrink-0" />
        <span className="select-text">{aviso.texto}</span>
        <button type="button" onClick={onFechar} className="-mr-1 shrink-0 rounded-full p-0.5 opacity-80 hover:opacity-100" aria-label="Fechar aviso">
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
