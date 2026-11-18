import React, { useState } from 'react';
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
import { calcularStatusVenda } from './services/calculadoraParcelas';
import type { Cliente, Loja, Parcela, Produto, Usuario, Venda } from './types/domain';

// Provisório: dados de exemplo em memória e login falso. Quando a API tiver login (RN-06),
// `entrar` chama a API e guarda o token; o resto das telas continua igual.

const CHAVE_SESSAO = 'rotacred.sessao';
const lerSessao = () => {
  try {
    return sessionStorage.getItem(CHAVE_SESSAO);
  } catch {
    return null;
  }
};
const gravarSessao = (id: string | null) => {
  try {
    if (id) sessionStorage.setItem(CHAVE_SESSAO, id);
    else sessionStorage.removeItem(CHAVE_SESSAO);
  } catch {
    /* navegação privada: só não lembra a sessão */
  }
};

function App() {
  const hoje = DATA_HOJE_PADRAO;
  const [lojas, setLojas] = useState<Loja[]>(LOJAS_INICIAIS);
  const [usuarios, setUsuarios] = useState<Usuario[]>(USUARIOS_INICIAIS);
  const [produtos, setProdutos] = useState<Produto[]>(PRODUTOS_INICIAIS);
  const [clientes] = useState<Cliente[]>(CLIENTES_INICIAIS);
  const [vendas, setVendas] = useState<Venda[]>(VENDAS_INICIAIS);
  const [usuarioId, setUsuarioId] = useState<string | null>(lerSessao);
  const [selecao, setSelecao] = useState<{ parcela: Parcela; venda: Venda; cliente: Cliente } | null>(null);

  const usuario = usuarios.find((u) => u.id === usuarioId && u.ativo) ?? null;
  const loja = usuario ? lojas.find((l) => l.id === usuario.lojaId) : undefined;

  const entrar = (email: string, senha: string): string | null => {
    const u = usuarios.find((x) => x.email.toLowerCase() === email.trim().toLowerCase());
    if (!u || senha !== SENHA_DEMO) return 'E-mail ou senha incorretos.';
    if (!u.ativo) return 'Seu acesso foi desativado. Fale com o dono da loja.'; // RN-07
    const l = lojas.find((x) => x.id === u.lojaId);
    if (u.perfil !== 'Admin' && l?.statusAssinatura === 'Cancelada')
      return 'O plano desta loja foi cancelado. Fale com o suporte do RotaCred.'; // RN-05
    setUsuarioId(u.id);
    gravarSessao(u.id);
    return null;
  };

  const sair = () => {
    setSelecao(null);
    setUsuarioId(null);
    gravarSessao(null);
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

  if (!loja) return null;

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

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>,
);
