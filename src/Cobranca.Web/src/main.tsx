import React, { useState } from 'react';
import ReactDOM from 'react-dom/client';
import './index.css';
import { AdminPanel, type LojaNova } from './components/AdminPanel';
import { loginNaApi, sairDaApi, usuarioDoToken } from './services/api';
import { somarDias } from './services/datas';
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
import { calcularParcelas, calcularStatusVenda, valorVendidoNoAcerto } from './services/calculadoraParcelas';
import type { ClienteNovo, PedidoVenda } from './components/NovaVenda';
import type { DadosAcerto } from './components/TelaAcerto';
import type { Cliente, FormaPagamento, Loja, Parcela, Produto, Usuario, Venda } from './types/domain';

// Provisório: as telas usam dados de exemplo em memória.
// O administrador já entra pela API (conta própria, configurada no .env com `criar-admin`).
// As contas das lojas de exemplo ainda usam a senha de demonstração, até a API servir os dados das lojas.

const ID_ADMIN = 'u-admin';

const CHAVE_SESSAO = 'rotacred.sessao';
const lerSessao = () => {
  try {
    const id = sessionStorage.getItem(CHAVE_SESSAO);
    // O admin só continua logado com um token válido da API.
    if (id === ID_ADMIN && usuarioDoToken()?.perfil !== 'Admin') return null;
    return id;
  } catch {
    return null;
  }
};
/** O admin de exemplo ganha o nome e o e-mail da conta que entrou pela API. */
const comAdminDaApi = (us: Usuario[]) => {
  const daApi = usuarioDoToken();
  if (daApi?.perfil !== 'Admin') return us;
  return us.map((u) => (u.id === ID_ADMIN ? { ...u, email: daApi.email, nome: daApi.email.split('@')[0] } : u));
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
  const [usuarios, setUsuarios] = useState<Usuario[]>(() => comAdminDaApi(USUARIOS_INICIAIS));
  const [produtos, setProdutos] = useState<Produto[]>(PRODUTOS_INICIAIS);
  const [clientes, setClientes] = useState<Cliente[]>(CLIENTES_INICIAIS);
  const [vendas, setVendas] = useState<Venda[]>(VENDAS_INICIAIS);
  const [usuarioId, setUsuarioId] = useState<string | null>(lerSessao);
  const [selecao, setSelecao] = useState<{ parcela: Parcela; venda: Venda; cliente: Cliente } | null>(null);

  const usuario = usuarios.find((u) => u.id === usuarioId && u.ativo) ?? null;
  const loja = usuario ? lojas.find((l) => l.id === usuario.lojaId) : undefined;

  const entrar = async (email: string, senha: string): Promise<string | null> => {
    const demo = usuarios.find((x) => x.perfil !== 'Admin' && x.email.toLowerCase() === email.trim().toLowerCase());
    if (!demo) {
      // Conta de verdade: confere na API
      const r = await loginNaApi(email.trim(), senha);
      if (!r.ok) return r.erro;
      if (r.usuario.perfil !== 'Admin') {
        sairDaApi();
        return 'Sua conta existe, mas as telas das lojas ainda usam dados de exemplo. Por enquanto, só o administrador entra pela conta própria.';
      }
      setUsuarios(comAdminDaApi);
      setUsuarioId(ID_ADMIN);
      gravarSessao(ID_ADMIN);
      return null;
    }
    const u = demo;
    if (senha !== SENHA_DEMO) return 'E-mail ou senha incorretos.';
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
    sairDaApi();
  };

  // Admin cria a loja com o dono; a loja começa em teste (RN-03).
  const criarLoja = (d: LojaNova) => {
    const id = crypto.randomUUID();
    setLojas((ls) => [
      ...ls,
      {
        id,
        nome: d.nome,
        cidade: d.cidade,
        statusAssinatura: 'EmTeste',
        multaEJurosAtivos: false,
        percentualMulta: 2,
        percentualJurosMensal: 1,
        minutosPorVisita: 10,
        clienteDesde: hoje,
        valorMensalidade: d.valorMensalidade,
        vencimentoMensalidade: somarDias(hoje, d.diasDeTeste),
      },
    ]);
    setUsuarios((us) => [
      ...us,
      {
        id: crypto.randomUUID(),
        lojaId: id,
        nome: d.donoNome,
        email: d.donoEmail,
        perfil: 'Dono',
        ativo: true,
        inicioExpediente: '08:00',
        fimExpediente: '18:00',
      },
    ]);
  };

  const atualizarLoja = (id: string, parcial: Partial<Loja>) =>
    setLojas((ls) => ls.map((l) => (l.id === id ? { ...l, ...parcial } : l)));
  const alterarProduto = (id: string, f: (p: Produto) => Produto) =>
    setProdutos((ps) => ps.map((p) => (p.id === id ? f(p) : p)));

  const confirmarPagamento = (parcelaId: string, valor: number, forma: FormaPagamento, fotoNotinhaUrl?: string) => {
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
                    forma,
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

  // RN-14 / RN-16: o cliente cadastrado pelo vendedor entra na carteira dele
  const cadastrarCliente = (dados: ClienteNovo): Cliente => {
    const novo: Cliente = { ...dados, id: crypto.randomUUID(), lojaId: usuario!.lojaId, vendedorId: usuario!.id };
    setClientes((cs) => [...cs, novo]);
    return novo;
  };

  const moverEstoque = (quantidades: Map<string, number>) =>
    setProdutos((ps) => ps.map((p) => (quantidades.has(p.id) ? { ...p, estoque: p.estoque + quantidades.get(p.id)! } : p)));

  /**
   * RN-17 a RN-23. Crediário: já nasce com parcelas. Consignado: nasce sem parcelas, aguardando o acerto.
   * Nos dois, o preço fica congelado no item e a mercadoria sai do estoque na hora (RN-11/RN-12).
   */
  const criarVenda = (pedido: PedidoVenda): Venda => {
    const vendaId = crypto.randomUUID();
    const lojaId = usuario!.lojaId;
    const consignado = pedido.modalidade === 'Consignado';
    const total = Math.round(pedido.itens.reduce((s, i) => s + i.produto.preco * i.quantidade, 0) * 100) / 100;
    const venda: Venda = {
      id: vendaId,
      lojaId,
      modalidade: pedido.modalidade,
      clienteId: pedido.clienteId,
      vendedorId: usuario!.id,
      criadaEm: `${hoje}T${new Date().toISOString().slice(11)}`,
      entrada: consignado ? 0 : pedido.entrada,
      frequencia: consignado ? undefined : pedido.frequencia,
      previsaoAcerto: consignado ? pedido.previsaoAcerto : undefined,
      status: consignado ? 'AguardandoAcerto' : 'Ativa',
      itens: pedido.itens.map(({ produto, quantidade }) => ({
        id: crypto.randomUUID(),
        lojaId,
        vendaId,
        produtoId: produto.id,
        nomeProduto: produto.nome,
        quantidade,
        precoUnitario: produto.preco,
      })),
      parcelas: consignado
        ? []
        : calcularParcelas(
            Math.round((total - pedido.entrada) * 100) / 100,
            pedido.quantidadeParcelas,
            pedido.frequencia,
            pedido.primeiroVencimento,
          ).map((p) => ({ ...p, id: crypto.randomUUID(), lojaId, vendaId, valorPago: 0, pagamentos: [] })),
    };
    setVendas((vs) => [...vs, venda]);
    moverEstoque(new Map(pedido.itens.map((i) => [i.produto.id, -i.quantidade])));
    return venda;
  };

  /**
   * Acerto do consignado (espelho de Venda.Acertar no C#): o devolvido volta ao estoque e o valor a pagar
   * vira parcela(s), a 1ª vencendo hoje. Só um acerto por venda.
   */
  const realizarAcerto = (vendaId: string, dados: DadosAcerto): Venda => {
    const venda = vendas.find((v) => v.id === vendaId)!;
    if (venda.modalidade !== 'Consignado' || venda.acerto) return venda;
    const acerto = { realizadoEm: new Date().toISOString(), realizadoPorId: usuario!.id, desconto: dados.desconto, itens: dados.itens };
    const aPagar = Math.round((valorVendidoNoAcerto({ itens: venda.itens, acerto }) - dados.desconto) * 100) / 100;
    const comAcerto: Venda = {
      ...venda,
      acerto,
      parcelas:
        aPagar > 0
          ? calcularParcelas(aPagar, dados.quantidadeParcelas, dados.frequencia, hoje).map((p) => ({
              ...p,
              id: crypto.randomUUID(),
              lojaId: venda.lojaId,
              vendaId,
              valorPago: 0,
              pagamentos: [],
            }))
          : [],
    };
    const atualizada = { ...comAcerto, status: calcularStatusVenda(comAcerto) };
    setVendas((vs) => vs.map((v) => (v.id === vendaId ? atualizada : v)));
    // O que não ficou nem foi brinde volta para o estoque
    moverEstoque(
      new Map(
        venda.itens.map((i) => {
          const a = dados.itens.find((x) => x.itemVendaId === i.id);
          return [i.produtoId, i.quantidade - (a?.quantidadeVendida ?? 0) - (a?.quantidadeBrinde ?? 0)];
        }),
      ),
    );
    return atualizada;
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
        onCriarLoja={criarLoja}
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
          onCadastrarCliente={cadastrarCliente}
          onCriarVenda={criarVenda}
          onRealizarAcerto={realizarAcerto}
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
