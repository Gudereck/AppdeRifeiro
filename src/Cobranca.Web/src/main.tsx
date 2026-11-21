import React, { useCallback, useEffect, useState } from 'react';
import ReactDOM from 'react-dom/client';
import { AlertCircle, CheckCircle2, LogOut, RefreshCw, X } from 'lucide-react';
import './index.css';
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
// Só para os atalhos de "contas de demonstração" da tela de login (as mesmas do comando `semente` da API)
import { LOJAS_INICIAIS, SENHA_DEMO, USUARIOS_INICIAIS } from './data/mockData';
import type { Cliente, FormaPagamento, Loja, Parcela, Usuario, Venda } from './types/domain';

// Tudo vem da API (src/Cobranca.Api/Telas). Cada ação chama a API e, em seguida, recarrega os dados da tela.

type Estado =
  | { tipo: 'carregando' }
  | { tipo: 'erro'; mensagem: string }
  | { tipo: 'loja'; dados: DadosLoja }
  | { tipo: 'admin'; dados: DadosAdmin };

type Aviso = { tipo: 'erro' | 'ok'; texto: string; fixo?: boolean };

const CONTAS_DEMO = USUARIOS_INICIAIS.filter((u) => u.perfil !== 'Admin');

function App() {
  const [sessao, setSessao] = useState<UsuarioDaApi | null>(usuarioDoToken);
  const [estado, setEstado] = useState<Estado>({ tipo: 'carregando' });
  const [selecao, setSelecao] = useState<{ parcela: Parcela; venda: Venda; cliente: Cliente } | null>(null);
  const [aviso, setAviso] = useState<Aviso | null>(null);

  const sair = useCallback(() => {
    sairDaApi();
    setSelecao(null);
    setSessao(null);
    setEstado({ tipo: 'carregando' });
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
    if (!r.ok) return r.erro;
    setEstado({ tipo: 'carregando' });
    setSessao(r.usuario);
    return null;
  };

  // ---------------------------------------------------------------- Telas

  if (!sessao) {
    return <LoginScreen usuarios={CONTAS_DEMO} lojas={LOJAS_INICIAIS} onEntrar={entrar} senhaDemo={SENHA_DEMO} />;
  }

  const avisoNaTela = aviso && <AvisoFlutuante aviso={aviso} onFechar={() => setAviso(null)} />;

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

  if (usuario.perfil === 'Vendedor') {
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
          onCadastrarCliente={cadastrarCliente}
          onCriarVenda={criarVenda}
          onRealizarAcerto={realizarAcerto}
          onSair={sair}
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

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>,
);
