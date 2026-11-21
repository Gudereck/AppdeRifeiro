import { Cliente, Loja, Parcela, Usuario, Venda } from '../types/domain';
import {
  aguardandoAcerto,
  diasDeAtrasoAcerto,
  diasDeAtrasoParcela,
  obterSaldoParcela,
  parcelaEstaAtrasada,
  valorDosItens,
} from './calculadoraParcelas';

/**
 * Rota de cobrança do dia (seção 7 do doc, RN-33 a RN-39).
 *
 * No sistema final a rota é calculada no servidor com OR-Tools (RN-38) e baixada para o celular.
 * Aqui fazemos uma versão local, para a tela já funcionar: vizinho mais próximo + melhoria 2-opt,
 * e corte por expediente tirando primeiro quem só vence hoje (RN-37).
 */

export interface Ponto {
  lat: number;
  lng: number;
}

export interface CobrancaDoCliente {
  cliente: Cliente;
  /** Parcelas atrasadas ou que vencem hoje, a mais antiga primeiro. */
  parcelas: { parcela: Parcela; venda: Venda }[];
  /** Consignados com acerto marcado para hoje ou atrasado: visita necessária mesmo sem parcela. */
  acertos: Venda[];
  totalDevido: number;
  /** Valor da mercadoria deixada que precisa ser acertada. */
  valorEmAcerto: number;
  diasAtraso: number; // 0 = só vence hoje
}

export interface Parada extends CobrancaDoCliente {
  ordem: number;
  chegada: string; // HH:mm
  kmDesdeAnterior: number;
}

export interface Rota {
  partida: Ponto | null;
  partidaDescricao: string;
  paradas: Parada[];
  /** Não couberam no expediente (RN-37). */
  ficamParaAmanha: CobrancaDoCliente[];
  /** Sem latitude/longitude: ficam fora da rota (RN-15). */
  semLocalizacao: CobrancaDoCliente[];
  kmTotal: number;
  terminaAs: string;
}

/** Velocidade média de deslocamento na cidade (a pé + carro/moto, com paradas). */
const KM_POR_HORA = 20;
/** Ruas não são linha reta: multiplica a distância em linha reta. */
const FATOR_RUAS = 1.35;

export function distanciaKm(a: Ponto, b: Ponto): number {
  const R = 6371;
  const rad = (g: number) => (g * Math.PI) / 180;
  const dLat = rad(b.lat - a.lat);
  const dLng = rad(b.lng - a.lng);
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(rad(a.lat)) * Math.cos(rad(b.lat)) * Math.sin(dLng / 2) ** 2;
  return 2 * R * Math.asin(Math.sqrt(h)) * FATOR_RUAS;
}

const paraMinutos = (hhmm: string) => {
  const [h, m] = hhmm.split(':').map(Number);
  return h * 60 + m;
};
const paraHora = (min: number) =>
  `${String(Math.floor(min / 60) % 24).padStart(2, '0')}:${String(Math.round(min % 60)).padStart(2, '0')}`;

const pontoDo = (c: Cliente): Ponto | null =>
  c.latitude != null && c.longitude != null ? { lat: c.latitude, lng: c.longitude } : null;

/** RN-33 e RN-34: quem entra na rota, um registro por cliente. */
export function cobrancasDoDia(clientes: Cliente[], vendas: Venda[], hoje: string): CobrancaDoCliente[] {
  return clientes
    .map((cliente) => {
      const parcelas = vendas
        .filter((v) => v.clienteId === cliente.id)
        .flatMap((venda) => venda.parcelas.map((parcela) => ({ parcela, venda })))
        .filter(({ parcela }) => obterSaldoParcela(parcela) > 0 && (parcelaEstaAtrasada(parcela, hoje) || parcela.vencimento === hoje))
        .sort((a, b) => a.parcela.vencimento.localeCompare(b.parcela.vencimento));
      // Consignado: o acerto marcado para hoje (ou atrasado) também é visita da rota
      const acertos = vendas
        .filter((v) => v.clienteId === cliente.id && aguardandoAcerto(v) && !!v.previsaoAcerto && v.previsaoAcerto <= hoje)
        .sort((a, b) => a.previsaoAcerto!.localeCompare(b.previsaoAcerto!));
      return {
        cliente,
        parcelas,
        acertos,
        totalDevido: Math.round(parcelas.reduce((s, p) => s + obterSaldoParcela(p.parcela), 0) * 100) / 100,
        valorEmAcerto: Math.round(acertos.reduce((s, v) => s + valorDosItens(v), 0) * 100) / 100,
        diasAtraso: Math.max(
          0,
          ...parcelas.map((p) => diasDeAtrasoParcela(p.parcela, hoje)),
          ...acertos.map((v) => diasDeAtrasoAcerto(v, hoje)),
        ),
      };
    })
    .filter((c) => c.parcelas.length > 0 || c.acertos.length > 0);
}

function ordenarMaisCurta(partida: Ponto, itens: CobrancaDoCliente[]): CobrancaDoCliente[] {
  // Vizinho mais próximo
  const restantes = [...itens];
  const ordem: CobrancaDoCliente[] = [];
  let atual = partida;
  while (restantes.length) {
    let melhor = 0;
    for (let i = 1; i < restantes.length; i++) {
      if (distanciaKm(atual, pontoDo(restantes[i].cliente)!) < distanciaKm(atual, pontoDo(restantes[melhor].cliente)!)) melhor = i;
    }
    const [prox] = restantes.splice(melhor, 1);
    ordem.push(prox);
    atual = pontoDo(prox.cliente)!;
  }
  // 2-opt: desfaz cruzamentos enquanto encurtar
  const pts = () => [partida, ...ordem.map((o) => pontoDo(o.cliente)!)];
  let melhorou = true;
  while (melhorou) {
    melhorou = false;
    const p = pts();
    for (let i = 1; i < p.length - 1; i++) {
      for (let k = i + 1; k < p.length; k++) {
        const antes = distanciaKm(p[i - 1], p[i]) + (k + 1 < p.length ? distanciaKm(p[k], p[k + 1]) : 0);
        const depois = distanciaKm(p[i - 1], p[k]) + (k + 1 < p.length ? distanciaKm(p[i], p[k + 1]) : 0);
        if (depois + 1e-9 < antes) {
          ordem.splice(i - 1, k - i + 1, ...ordem.slice(i - 1, k).reverse());
          melhorou = true;
          break;
        }
      }
      if (melhorou) break;
    }
  }
  return ordem;
}

function montar(partida: Ponto, itens: CobrancaDoCliente[], inicio: string, minutosVisita: number) {
  const ordem = ordenarMaisCurta(partida, itens);
  let relogio = paraMinutos(inicio);
  let anterior = partida;
  let km = 0;
  const paradas: Parada[] = ordem.map((item, i) => {
    const ponto = pontoDo(item.cliente)!;
    const trecho = distanciaKm(anterior, ponto);
    km += trecho;
    relogio += (trecho / KM_POR_HORA) * 60;
    const parada: Parada = { ...item, ordem: i + 1, chegada: paraHora(relogio), kmDesdeAnterior: trecho };
    relogio += minutosVisita; // RN-36
    anterior = ponto;
    return parada;
  });
  return { paradas, km, fim: relogio };
}

/** Monta a rota do vendedor para hoje. */
export function montarRota(vendedor: Usuario, loja: Loja, clientes: Cliente[], vendas: Venda[], hoje: string): Rota {
  const doDia = cobrancasDoDia(clientes, vendas, hoje);
  const semLocalizacao = doDia.filter((c) => !pontoDo(c.cliente));
  let naRota = doDia.filter((c) => pontoDo(c.cliente));

  // RN-35: sai do ponto de partida do vendedor (se não tiver, do primeiro cliente)
  const partida: Ponto | null =
    vendedor.partidaLatitude != null && vendedor.partidaLongitude != null
      ? { lat: vendedor.partidaLatitude, lng: vendedor.partidaLongitude }
      : naRota[0]
        ? pontoDo(naRota[0].cliente)
        : null;

  const vazia: Rota = {
    partida,
    partidaDescricao: vendedor.partidaEndereco ?? 'primeiro cliente',
    paradas: [],
    ficamParaAmanha: [],
    semLocalizacao,
    kmTotal: 0,
    terminaAs: vendedor.inicioExpediente,
  };
  if (!partida || naRota.length === 0) return vazia;

  // RN-37: se não couber no expediente, sai primeiro quem tem menos atraso (vence hoje = 0)
  const fimExpediente = paraMinutos(vendedor.fimExpediente);
  const ficamParaAmanha: CobrancaDoCliente[] = [];
  let r = montar(partida, naRota, vendedor.inicioExpediente, loja.minutosPorVisita);
  while (r.fim > fimExpediente && naRota.length > 1) {
    const menosUrgente = [...naRota].sort((a, b) => a.diasAtraso - b.diasAtraso || a.totalDevido - b.totalDevido)[0];
    naRota = naRota.filter((c) => c !== menosUrgente);
    ficamParaAmanha.push(menosUrgente);
    r = montar(partida, naRota, vendedor.inicioExpediente, loja.minutosPorVisita);
  }

  return {
    ...vazia,
    paradas: r.paradas,
    ficamParaAmanha,
    kmTotal: r.km,
    terminaAs: paraHora(r.fim),
  };
}

/** Link do Google Maps com a rota inteira (abre o app de mapas no celular). */
export function linkGoogleMaps(rota: Rota): string | null {
  if (!rota.partida || rota.paradas.length === 0) return null;
  const p = (pt: Ponto) => `${pt.lat},${pt.lng}`;
  const pontos = rota.paradas.map((s) => pontoDo(s.cliente)!);
  const destino = pontos[pontos.length - 1];
  const paradas = pontos.slice(0, -1).map(p).join('|');
  return (
    `https://www.google.com/maps/dir/?api=1&travelmode=driving&origin=${p(rota.partida)}&destination=${p(destino)}` +
    (paradas ? `&waypoints=${encodeURIComponent(paradas)}` : '')
  );
}
