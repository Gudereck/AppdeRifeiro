import { useEffect, useRef } from 'react';
import L from 'leaflet';
import 'leaflet/dist/leaflet.css';
import { Rota } from '../services/rota';

interface MapaRotaProps {
  rota: Rota;
  /** Ids dos clientes já resolvidos hoje (aparecem em cinza). */
  concluidos: Set<string>;
  onSelecionar?: (clienteId: string) => void;
}

const marcador = (texto: string, classe: string) =>
  L.divIcon({
    className: '',
    html: `<div class="${classe}">${texto}</div>`,
    iconSize: [30, 30],
    iconAnchor: [15, 15],
  });

/** Mapa com a partida, as paradas numeradas e a linha da rota. */
export function MapaRota({ rota, concluidos, onSelecionar }: MapaRotaProps) {
  const div = useRef<HTMLDivElement>(null);
  const mapa = useRef<L.Map | null>(null);
  const camada = useRef<L.LayerGroup | null>(null);

  useEffect(() => {
    if (!div.current || mapa.current) return;
    mapa.current = L.map(div.current, { zoomControl: true, attributionControl: true });
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '&copy; OpenStreetMap',
    }).addTo(mapa.current);
    camada.current = L.layerGroup().addTo(mapa.current);
    // Recalcula o tamanho sempre que o contêiner mudar (troca de aba, grid, giro do celular)
    const obs = new ResizeObserver(() => mapa.current?.invalidateSize());
    obs.observe(div.current);
    return () => {
      obs.disconnect();
      mapa.current?.remove();
      mapa.current = null;
    };
  }, []);

  useEffect(() => {
    const m = mapa.current;
    const g = camada.current;
    if (!m || !g) return;
    g.clearLayers();
    if (!rota.partida) {
      m.setView([-23.55, -46.63], 11);
      return;
    }

    const linha: L.LatLngExpression[] = [[rota.partida.lat, rota.partida.lng]];
    L.marker([rota.partida.lat, rota.partida.lng], {
      icon: marcador('▶', 'marcador-rota marcador-partida'),
      title: `Saída: ${rota.partidaDescricao}`,
    }).addTo(g);

    for (const p of rota.paradas) {
      const pos: L.LatLngExpression = [p.cliente.latitude!, p.cliente.longitude!];
      linha.push(pos);
      const feito = concluidos.has(p.cliente.id);
      const urg = p.diasAtraso > 0 ? 'marcador-atrasado' : 'marcador-hoje';
      L.marker(pos, {
        icon: marcador(feito ? '✓' : String(p.ordem), `marcador-rota ${feito ? 'marcador-feito' : urg}`),
        title: `${p.ordem}. ${p.cliente.nome}`,
      })
        .on('click', () => onSelecionar?.(p.cliente.id))
        .addTo(g);
    }

    L.polyline(linha, { color: '#059669', weight: 4, opacity: 0.75, dashArray: '6 8' }).addTo(g);
    m.fitBounds(L.latLngBounds(linha), { padding: [28, 28], maxZoom: 15 });
    // o contêiner pode ter mudado de tamanho (troca de aba)
    setTimeout(() => m.invalidateSize(), 0);
  }, [rota, concluidos, onSelecionar]);

  return <div ref={div} className="h-64 w-full sm:h-80 lg:h-full lg:min-h-[28rem]" role="img" aria-label="Mapa da rota do dia" />;
}
