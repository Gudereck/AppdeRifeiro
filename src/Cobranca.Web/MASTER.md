# Design System Master Blueprint — Sistema de Vendas e Cobrança (Porta a Porta)

> **Metodologias Aplicadas:**
> 1. **UI/UX Pro Max (`ui-ux-pro-max`)**: Design-System First, paleta semântica de alto contraste (otimizada para leitura externa sob luz solar no modo vendedor e densidade analítica limpa no painel do dono), tipografia com `tabular-nums` obrigatório em cifras/parcelas/datas, zero layout genérico.
> 2. **Emil Kowalski Design Engineering (`emil-design-eng`, `animate`, `gestures`)**:
>    - **Curvas de Animação Naturais**: Toda entrada de elemento usa `cubic-bezier(0.22, 1, 0.36, 1)` (`ease-out` customizado). Nunca `ease-in` em entradas.
>    - **Anti-`scale(0)`**: Modais, *Bottom Sheets* (estilo *Vaul*) e *Toasts* (estilo *Sonner*) iniciam de `scale(0.96)` + `opacity: 0`, nunca de `scale(0)`.
>    - **Duração < 240ms**: Micro-interações rápidas (`150ms–220ms`), animando exclusivamente `transform` e `opacity`.
>    - **Bordas por Sombras em Camadas (`shadow-ring`)**: Superfícies separadas por `0 0 0 1px rgba(15, 23, 42, 0.06), 0 2px 8px -2px rgba(15, 23, 42, 0.05)` em vez de bordas sólidas pesadas.

---

## 1. Tokens Visuais & Tipografia

- **Fonte Principal (UI & Rótulos)**: `Plus Jakarta Sans` / `Inter` (pesos 400, 500, 600, 700).
- **Fonte Numérica & Monetária (Cifras, Parcelas, Códigos RN)**: `JetBrains Mono` ou `font-variant-numeric: tabular-nums` em todos os preços, saldos, contadores de estoque e cronômetros de visita.
- **Paleta Semântica**:
  - **Superfície Base**: `#F8FAFC` (`slate-50`) com cards em `#FFFFFF` e destaque executivo em `#0F172A` (`slate-900`).
  - **Primária (Confiança & Cobrança)**: Esmeralda Profundo `#059669` (`emerald-600`) / hover `#047857`.
  - **Status de Parcela (RN-27 & RN-28)**:
    - `Paga`: `#ECFDF5` / texto `#047857` / ponto `#10B981`
    - `Parcial`: `#FFFBEB` / texto `#B45309` / ponto `#F59E0B`
    - `Aberta (Em dia)`: `#F1F5F9` / texto `#334155` / ponto `#64748B`
    - `Atrasada (Vencimento < Hoje && Saldo > 0)`: `#FEF2F2` / texto `#B91C1C` / ponto pulsante `#EF4444`
  - **Alerta de Estoque (RN-12 `Estoque <= 0`)**: Âmbar/Vermelho com badge indicando venda offline pendente de reposição.

---

## 2. Arquitetura de Dupla Visão (Dono vs. Vendedor em Campo)

### A. Visão do Dono da Loja (Desktop / Gestão Executiva)
1. **Visão Geral & Saúde Financeira**:
   - Recebido no mês vs. A receber vs. Inadimplência (`RN-28`).
   - Controle de Assinatura da Loja (`RN-03`, `RN-04`, `RN-05`: `EmTeste`, `Ativa`, `Atrasada`, `Cancelada`) e configuração de Multa/Juros (`RN-29` a `RN-31`) e Tempo por Visita (`RN-36`).
2. **Catálogo & Estoque Inteligente (`RN-09` a `RN-13`, `RN-48`)**:
   - Destaque imediato para itens com `PrecisaReposicao` (`Estoque <= 0`, inclusive estoque negativo gerado por vendas offline `RN-12`) e controle de `QuantidadeAvariada` (`RN-48`).
3. **Equipe de Vendedores & Rotas (`RN-06`, `RN-07`, `RN-35`)**:
   - Expediente (`InicioExpediente` – `FimExpediente`), ponto de partida (`PartidaLatitude`/`Longitude`), carteira de clientes e desempenho de recebimento.

### B. Visão do Vendedor em Campo (Mobile-First / Porta a Porta)
1. **Rota do Dia (`RN-15`, `RN-35`, `RN-36`)**:
   - Sequência inteligente de visitas com horário estimado (baseado em `InicioExpediente` e `MinutosPorVisita`), distância, indicador de clientes sem GPS (`RN-15: Fora da rota`), atalho de WhatsApp/Mapa e botão de **Receber Agora**.
2. **Drawer Rápido de Cobrança (`RN-25` a `RN-28`)**:
   - *Bottom sheet* fluido estilo *Vaul* com botões de preenchimento rápido ("Valor Total da Parcela", "Metade"), validação em tempo real de `RN-26` (impede pagamento acima do saldo da parcela), anexo de foto da notinha (`FotoNotinhaUrl`) e atualização instantânea do status da venda (`RN-24`).
3. **PDV Porta a Porta — Nova Venda (`RN-17` a `RN-23`)**:
   - Seleção rápida de cliente e produtos (com preço congelado `RN-17`), entrada (`RN-19`), frequência (`Semanal`, `Quinzenal`, `Mensal` `RN-20`) e **Simulador de Parcelas em Tempo Real** idêntico à `CalculadoraParcelas.cs` (`RN-22`: truncamento em 2 casas e ajuste de centavos na última parcela, até 12x).
