import React, { useEffect, useState } from 'react';
import ReactDOM from 'react-dom/client';
import './index.css';
import { AdminPanel } from './components/AdminPanel';
import { LoginScreen } from './components/LoginScreen';
import { OwnerDashboard } from './components/OwnerDashboard';
import { PaymentDrawer } from './components/PaymentDrawer';
import { VendedorApp } from './components/VendedorApp';
import {
  CLIENTES_INICIAIS,
  DATA_HOJE_PADRAO,
  LOJAS_INICIAIS,
  PRODUTOS_INICIAIS,
  SENHA_DEMO,
  USUARIOS_INICIAIS,
  VENDAS_INICIAIS,
} from './data/mockData';
import { auth, ErroApi, quandoPerderSessao, type UsuarioLogado } from './services/api';
import { calcularStatusVenda } from './services/calculadoraParcelas';
import type { Cliente, Loja, Parcela, Produto, Usuario, Venda } from './types/domain';

// O login é de verdade (API, RN-06). As telas ainda usam os dados de exemplo em memória:
// a pessoa logada é ligada à conta de exemplo com o mesmo e-mail. Isso sai quando as telas
// passarem a ler da API.

function App() {
  const hoje = DATA_HOJE_PADRAO;
  const [lojas, setLojas] = useState<Loja[]>(LOJAS_INICIAIS);
  const [usuarios, setUsuarios] = useState<Usuario[]>(USUARIOS_INICIAIS);
  const [produtos, setProdutos] = useState<Produto[]>(PRODUTOS_INICIAIS);
  const [clientes] = useState<Cliente[]>(CLIENTES_INICIAIS);
  const [vendas, setVendas] = useState<Venda[]>(VENDAS_INICIAIS);
  const [logado, setLogado] = useState<UsuarioLogado | null>(auth.usuarioDaSessao);
  const [selecao, setSelecao] = useState<{ parcela: Parcela; venda: Venda; cliente: Cliente } | null>(null);

  // Ao abrir o site, confere com a API se a sessão guardada ainda vale.
  useEffect(() => {
    quandoPerderSessao(() => setLogado(null));
    auth.conferir().then(setLogado);
  }, []);

  const usuario = logado ? usuarioDasTelas(logado, usuarios) : null;
  const loja = usuario ? lojas.find((l) => l.id === usuario.lojaId) : undefined;

  /** RN-05, RN-06 e RN-07 são conferidas pela API. Devolve a mensagem de erro, ou null se entrou. */
  const entrar = async (email: string, senha: string): Promise<string | null> => {
    try {
      setLogado(await auth.entrar(email, senha));
      return null;
    } catch (e) {
      return e instanceof ErroApi ? e.message : 'Não foi possível entrar. Tente de novo.';
    }
  };

  const sair = () => {
    setSelecao(null);
    auth.sair();
    setLogado(null);
  };

  const atualizarLoja = (id: string, parcial: Partial<Loja>) =>
    setLojas((ls) => ls.map((l) => (l.id === id ? { ...l, ...parcial } : l)));
  const alterarProduto = (id: string, f: (p: Produto) => Produto) =>
    setProdutos((ps) => ps.map((p) => (p.id === id ? f(p) : p)));

  const confirmarPagamento = (parcelaId: string, valor: number, fotoNotinhaUrl?: string) => {
    setVendas((vs) =>
      vs.map((v) => {
        if (!v.parcelas.some((p) => p.id === parcelaId)) return v;
        const parcelas = v.parcelas.map((p) =>
          p.id !== parcelaId
            ? p
            : {
                ...p,
                valorPago: Math.round((p.valorPago + valor) * 100) / 100,
                pagamentos: [
                  ...p.pagamentos,
                  {
                    id: crypto.randomUUID(),
                    lojaId: p.lojaId,
                    parcelaId,
                    valor,
                    recebidoEm: new Date().toISOString(),
                    recebidoPorId: usuario?.id ?? '',
                    fotoNotinhaUrl,
                  },
                ],
              },
        );
        const atualizada = { ...v, parcelas };
        return { ...atualizada, status: calcularStatusVenda(atualizada) };
      }),
    );
    setSelecao(null);
  };

  if (!usuario) {
    return <LoginScreen usuarios={usuarios} lojas={lojas} onEntrar={entrar} senhaDemo={SENHA_DEMO} />;
  }

  if (usuario.perfil === 'Admin') {
    return (
      <AdminPanel
        lojas={lojas}
        usuarios={usuarios}
        hoje={hoje}
        usuarioNome={usuario.nome}
        onSair={sair}
        onAtualizarLoja={atualizarLoja}
      />
    );
  }

  if (!loja) {
    return (
      <div className="flex min-h-screen flex-col items-center justify-center gap-3 p-6 text-center">
        <p className="text-slate-700">Entrou como {usuario.nome}, mas esta conta ainda não tem dados para mostrar.</p>
        <button onClick={sair} className="rounded-lg bg-emerald-600 px-4 py-2 text-sm font-semibold text-white">
          Sair
        </button>
      </div>
    );
  }

  // RN-02: cada pessoa só enxerga os dados da própria loja
  const daLoja = <T extends { lojaId: string }>(xs: T[]) => xs.filter((x) => x.lojaId === loja.id);
  const clientesLoja = daLoja(clientes);
  const vendasLoja = daLoja(vendas);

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
      onConfirmarPagamento={confirmarPagamento}
    />
  );
  const abrirPagamento = (parcela: Parcela, venda: Venda, cliente: Cliente) => setSelecao({ parcela, venda, cliente });

  if (usuario.perfil === 'Vendedor') {
    // RN-16: o vendedor só vê os próprios clientes
    const meusClientes = clientesLoja.filter((c) => c.vendedorId === usuario.id);
    const ids = new Set(meusClientes.map((c) => c.id));
    return (
      <>
        <VendedorApp
          vendedor={usuario}
          loja={loja}
          clientes={meusClientes}
          vendas={vendasLoja.filter((v) => ids.has(v.clienteId))}
          produtos={daLoja(produtos)}
          hoje={hoje}
          onAbrirPagamento={abrirPagamento}
          onSair={sair}
        />
        {gaveta}
      </>
    );
  }

  return (
    <>
      <OwnerDashboard
        loja={loja}
        usuarios={daLoja(usuarios)}
        produtos={daLoja(produtos)}
        clientes={clientesLoja}
        vendas={vendasLoja}
        hoje={hoje}
        usuarioNome={usuario.nome}
        onSair={sair}
        onAbrirPagamento={abrirPagamento}
        onAdicionarProduto={(nome, categoria, preco, estoque, fotoUrl) =>
          setProdutos((ps) => [
            ...ps,
            {
              id: crypto.randomUUID(),
              lojaId: loja.id,
              nome,
              categoria,
              preco,
              estoque,
              fotoUrl,
              quantidadeAvariada: 0,
              cadastradoPorId: usuario.id,
              ativo: true,
            },
          ])
        }
        onAjustarEstoque={(id, delta) => alterarProduto(id, (p) => ({ ...p, estoque: p.estoque + delta }))}
        onRegistrarAvaria={(id) =>
          alterarProduto(id, (p) => ({ ...p, estoque: p.estoque - 1, quantidadeAvariada: p.quantidadeAvariada + 1 }))
        }
        onAlternarAtivoProduto={(id) => alterarProduto(id, (p) => ({ ...p, ativo: !p.ativo }))}
        onAlterarPrecoProduto={(id, preco) => alterarProduto(id, (p) => ({ ...p, preco }))}
        onAlterarFotoProduto={(id, fotoUrl) => alterarProduto(id, (p) => ({ ...p, fotoUrl }))}
        onAlternarAtivoUsuario={(id) => setUsuarios((us) => us.map((u) => (u.id === id ? { ...u, ativo: !u.ativo } : u)))}
        onAtualizarLoja={(parcial) => atualizarLoja(loja.id, parcial)}
      />
      {gaveta}
    </>
  );
}

/** Ponte provisória: liga a pessoa logada na API à conta de exemplo com o mesmo e-mail. */
function usuarioDasTelas(logado: UsuarioLogado, exemplos: Usuario[]): Usuario {
  const exemplo = exemplos.find((u) => u.email.toLowerCase() === logado.email.toLowerCase());
  if (exemplo) return { ...exemplo, nome: logado.nome, perfil: logado.perfil };
  return {
    id: logado.id,
    lojaId: logado.lojaId ?? '',
    nome: logado.nome,
    email: logado.email,
    perfil: logado.perfil,
    ativo: true,
    inicioExpediente: '08:00',
    fimExpediente: '18:00',
  };
}

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>,
);
