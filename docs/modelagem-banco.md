# Modelagem do banco (normalizada até a 3ª forma normal)

Banco: PostgreSQL, via EF Core. Cada regra RN-xx citada aqui está no doc "Regras de negócio: Sistema de Vendas e Cobrança".
São 28 tabelas, 47 chaves estrangeiras compostas por loja e 38 restrições CHECK.

## Os dois jeitos de vender

| | Crediário | Consignado |
|---|---|---|
| Na porta do cliente | Venda fechada: itens, entrada e parcelas | A mercadoria fica com o cliente até a data de acerto |
| Depois | Cobra as parcelas | **Acerto**: o que o cliente ficou, o que ganhou de brinde e o que devolveu |
| Dívida | As parcelas | O valor do acerto vira parcela(s); a primeira vence no dia do acerto |
| Estoque | Sai do estoque do vendedor na venda | Sai na entrega; o devolvido volta no acerto |

**A cobrança é uma só.** Nos dois casos, o que o cliente deve é uma `Parcela`. Por isso a rota, o atraso, os pagamentos (PIX, dinheiro, cartão, cheque), os descontos e a perda (calote) funcionam igual para os dois.

## Resumo das decisões de normalização

| Forma normal | Problema | Correção |
|---|---|---|
| 1FN: valores atômicos | `Cliente.Endereco` guardava rua, número, complemento e bairro num texto só | Endereço em colunas: `Logradouro`, `Numero`, `Complemento`, `Bairro`, `Cidade`, `UF`, `Cep`, `Referencia` |
| 1FN | Categoria do produto como texto livre | Tabela `Categorias` (e `CategoriasDespesa` para despesas) |
| 1FN | Pagamento em várias formas num registro só | Um `Pagamento` por forma (PIX + dinheiro = 2 registros) |
| 2FN | Nenhuma violação (chaves simples) | Chaves únicas naturais: `(VendaId, VariacaoId)`, `(ProdutoId, Cor, Tamanho)`, `(VendaId, Numero)`, `(AcertoId, ItemVendaId)`, `(RotaId, Ordem)` |
| 3FN: sem dados derivados | `Parcela.ValorPago`, saldo e status | Calculados de `Pagamentos` e `DescontosParcela` |
| 3FN | `Venda.Status` | Calculado (aguardando acerto, ativa, quitada, devolvida) |
| 3FN | `Venda.Frequencia` repetida | Removida: as datas das parcelas já dizem o intervalo |
| 3FN | Situação da assinatura da loja | Calculada de `Assinaturas` e `Mensalidades` |
| 3FN | Estoque e avariados guardados no produto | Saldos calculados de `MovimentosEstoque` por local |
| 3FN | Quantidade devolvida e valores do acerto | Calculados: devolvido = deixado − vendido − brinde |
| 3FN | Totais do fechamento | Calculados dos lançamentos do período, que ficam travados |
| Estrutura | Administrador do sistema sem lugar | Tabela `Administradores`, fora das lojas |
| Estrutura | Nada impedia misturar lojas | Chaves estrangeiras compostas `(LojaId, Id)` |

## Desnormalizações mantidas de propósito

1. **`LojaId` nas tabelas filhas**: necessário para o filtro por loja (RN-02). A chave estrangeira composta `(LojaId, PaiId) → Pai(LojaId, Id)` impede que seja diferente do pai.
2. **`ItemVenda.PrecoUnitario`**: o preço no momento da venda (RN-17), um fato da venda. O acerto usa esse mesmo preço.
3. **`Ocorrencia.PrecoNovo`**: o preço do produto novo no momento da troca.
4. **`Mensalidade.Valor`**: o valor cobrado naquele mês, mesmo que o plano mude depois.
5. **`Cidade` e `UF` junto do `Cep`**: o CEP é opcional e não há tabela de CEPs.
6. **`ParadaRota.ChegadaPrevista` e `Rota.DistanciaKm`**: o resultado do cálculo da rota, guardado como foi gerado (RN-39).

## Tabelas

Toda tabela de loja tem `Id uuid` (pode ser gerado no celular, RN-40), `LojaId`, a chave alternativa `(LojaId, Id)`, `CriadoEm`, `AtualizadoEm` e a versão de linha (`xmin`) usada na sincronização (RN-42/44).

### Plataforma (sem LojaId)

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Planos` | Nome, ValorMensal, Ativo | ValorMensal ≥ 0 |
| `Lojas` | NomeFantasia, Documento, Telefone, Cidade, UF, CriadaEm, MultaEJurosAtivos, PercentualMulta, PercentualJurosMensal, MinutosPorVisita, ChavePix | Documento único; multa 0–2% (RN-30) |
| `Assinaturas` | LojaId, PlanoId, Inicio, FimTeste, DiaVencimento, CanceladaEm, CobrarAPartirDe | Uma aberta por loja; dia 1–28. CobrarAPartirDe: depois de reativar, os meses cancelados não são cobrados |
| `Mensalidades` | AssinaturaId, Competencia, Vencimento, Valor, PagaEm | Única por (AssinaturaId, Competencia). Geradas todo dia pela API (`GeradorDeMensalidades`) |
| `Administradores` | Nome, Email, SenhaHash, Ativo | Email único |
| `RedefinicoesSenha` | UsuarioId, CodigoHash, CriadaEm, ExpiraEm, UsadaEm | "Esqueci a senha": o banco guarda só o hash do código do link; vale 1 hora e uma vez |

Situação da loja (RN-03): **Cancelada** se tem `CanceladaEm`; **EmTeste** até `FimTeste`; **Atrasada** se há mensalidade vencida sem `PagaEm`; senão **Ativa**.

### Pessoas e clientes

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Usuarios` | LojaId, Nome, Email, SenhaHash, Perfil (Dono/Vendedor), Ativo, expediente, ponto de partida, ChavePix | Email único no sistema todo |
| `Clientes` | LojaId, VendedorId, Nome, Telefone, Cpf, endereço em colunas, Latitude, Longitude | CPF único na loja (quando informado); latitude e longitude juntas |

### Catálogo e estoque

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Categorias` | LojaId, Nome | Única por loja |
| `Produtos` | LojaId, CategoriaId, Nome, Preco, FotoUrl, CadastradoPorId, Ativo | Preco > 0 |
| `Variacoes` | LojaId, ProdutoId, Cor, Tamanho, Codigo, PrecoProprio, FotoUrl, Ativo | Única por (ProdutoId, Cor, Tamanho), contando vazio como valor; Codigo único por loja; PrecoProprio vazio ou > 0 |
| `LocaisEstoque` | LojaId, Nome, Tipo (Deposito / Vendedor / Avariados), ResponsavelId, Ativo | Tipo Vendedor ⇔ tem responsável; um estoque por vendedor; um local de avariados por loja |
| `Transferencias` | LojaId, OrigemId, DestinoId, RealizadaEm, RealizadaPorId | Origem ≠ destino |
| `MovimentosEstoque` | LojaId, VariacaoId, LocalId, Tipo, Quantidade, UsuarioId, e no máximo uma origem: ItemVendaId, AcertoId, OcorrenciaId ou TransferenciaId | Quantidade ≠ 0; uma saída por item de venda |

**Produto e variação.** O produto é o modelo do catálogo (nome, categoria, foto, preço base). O que tem estoque e entra na venda é a **variação**: a cor e/ou o tamanho. Produto sem opções tem uma única variação, a *padrão* (Cor e Tamanho vazios), que a tela nem mostra. O preço da variação é o `PrecoProprio` ou, se vazio, o preço do produto; é esse preço que fica congelado no item da venda (RN-17). Ao incluir a primeira cor/tamanho num produto que só tinha a padrão, a padrão é transformada nela, e o estoque que já existia continua contando.

Saldo de uma variação num local = soma de `Quantidade` dos movimentos daquele local (pode ficar negativo, RN-12). O saldo do produto é a soma das variações. O estoque do vendedor é o que ele leva no carro. O depósito abastece os vendedores por transferência.

Quem acessa: o dono lê e altera tudo. O **vendedor lê** o catálogo e o estoque da loja (o próprio e o do depósito), mas não altera preço nem estoque. As vendas, acertos e trocas que ele registra geram os movimentos automaticamente.

### Vendas e cobrança

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Vendas` | LojaId, Modalidade, ClienteId, VendedorId, CriadaEm, Entrada, PrevisaoAcerto, AssinaturaClienteUrl | Consignado: tem PrevisaoAcerto e Entrada = 0. Crediário: sem PrevisaoAcerto |
| `ItensVenda` | LojaId, VendaId, VariacaoId, Quantidade, PrecoUnitario | Única por (VendaId, VariacaoId). O produto vem da variação (não é repetido) |
| `Acertos` | LojaId, VendaId, RealizadoEm, RealizadoPorId, Desconto, AssinaturaClienteUrl | Um por venda; desconto ≥ 0 |
| `AcertosItens` | LojaId, AcertoId, ItemVendaId, QuantidadeVendida, QuantidadeBrinde | Único por (AcertoId, ItemVendaId); quantidades ≥ 0 |
| `Parcelas` | LojaId, VendaId, Numero, Vencimento, Valor, PerdaRegistradaEm, PerdaRegistradaPorId | Única por (VendaId, Numero); valor > 0; perda com data e responsável juntos |
| `Pagamentos` | LojaId, ParcelaId, Valor, Forma, RecebidoEm, RecebidoPorId, FotoReciboUrl | Valor > 0 |
| `DescontosParcela` | LojaId, ParcelaId, Valor, Motivo, ConcedidoEm, ConcedidoPorId | Valor > 0 |

Calculados: total, valor parcelado e situação da venda; valor vendido, a pagar, devolvido e eficiência do acerto; valor pago, descontado, saldo, status e atraso da parcela.
**Perda** (calote): a parcela sai da cobrança e da rota e conta como prejuízo. Só o dono pode desfazer.

### Trocas e devoluções (seção 9)

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Ocorrencias` | LojaId, ItemVendaId, Tipo, Quantidade, ComDefeito, Motivo, VariacaoNovaId, PrecoNovo, Acerto, Valor, FotoUrl, RegistradaEm, RegistradaPorId | Variação nova só na troca por outro produto (ou outra cor/tamanho), e diferente da trocada |
| `Creditos` | LojaId, ClienteId, OcorrenciaId, Valor, UsadoNaVendaId | Valor > 0 (RN-52) |

### Rota e visitas (seção 7)

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Rotas` | LojaId, VendedorId, Data, GeradaEm, DistanciaKm | Uma por vendedor por dia |
| `ParadasRota` | LojaId, RotaId, ClienteId, Ordem, ChegadaPrevista | Única por (RotaId, Ordem) e (RotaId, ClienteId) |
| `Visitas` | LojaId, VendedorId, ClienteId, ParadaRotaId, RealizadaEm, Latitude, Longitude, Resultado, Observacao, VoltarEm | "Pediu prazo" exige VoltarEm; latitude e longitude juntas |

A visita é o check-in: prova que o vendedor esteve lá, com local e resultado (pagou, ausente, pediu prazo, recusou…), mesmo sem pagamento.

### Operação do vendedor

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `CategoriasDespesa` | LojaId, Nome | Única por loja |
| `Despesas` | LojaId, UsuarioId, CategoriaId, Valor, Data, Descricao, FotoComprovanteUrl | Valor > 0 |
| `Lembretes` | LojaId, UsuarioId, ClienteId, ParcelaId, Quando, Texto, ConcluidoEm | — |
| `Fechamentos` | LojaId, VendedorId, Inicio, Fim, FechadoEm, FechadoPorId | Fim ≥ início; períodos do mesmo vendedor não se sobrepõem (checado no domínio) |

**Fechamento**: o dono confere o período do vendedor (vendas, acertos, pagamentos, despesas) e fecha. Depois disso, nenhum lançamento daquele vendedor naquele período pode ser criado, alterado ou apagado.

## Diagrama

```mermaid
erDiagram
    Planos ||--o{ Assinaturas : ""
    Lojas ||--o{ Assinaturas : ""
    Assinaturas ||--o{ Mensalidades : ""
    Lojas ||--o{ Usuarios : ""
    Usuarios ||--o{ Clientes : "vendedor"
    Usuarios ||--o| LocaisEstoque : "estoque do vendedor"
    Categorias ||--o{ Produtos : ""
    Produtos ||--|{ Variacoes : "cor/tamanho"
    LocaisEstoque ||--o{ MovimentosEstoque : ""
    Variacoes ||--o{ MovimentosEstoque : ""
    LocaisEstoque ||--o{ Transferencias : "origem/destino"
    Transferencias ||--o{ MovimentosEstoque : ""
    Clientes ||--o{ Vendas : ""
    Vendas ||--|{ ItensVenda : ""
    Variacoes ||--o{ ItensVenda : ""
    Vendas ||--o| Acertos : "consignado"
    Acertos ||--|{ AcertosItens : ""
    ItensVenda ||--o| AcertosItens : ""
    Acertos ||--o{ MovimentosEstoque : "retorno"
    ItensVenda ||--o| MovimentosEstoque : "saída"
    Vendas ||--o{ Parcelas : ""
    Parcelas ||--o{ Pagamentos : ""
    Parcelas ||--o{ DescontosParcela : ""
    ItensVenda ||--o{ Ocorrencias : ""
    Ocorrencias ||--o{ MovimentosEstoque : ""
    Clientes ||--o{ Creditos : ""
    Usuarios ||--o{ Rotas : "vendedor"
    Rotas ||--|{ ParadasRota : ""
    Clientes ||--o{ Visitas : ""
    ParadasRota ||--o| Visitas : ""
    Usuarios ||--o{ Despesas : ""
    CategoriasDespesa ||--o{ Despesas : ""
    Usuarios ||--o{ Lembretes : ""
    Usuarios ||--o{ Fechamentos : "vendedor"
```

## Migrations e o banco de produção

A cadeia de migrations é a que já rodou na VPS: `Inicial`, `ModelagemNormalizada`, `ContaEMensalidades`, `VariacoesDeProduto`.
Em cima dela, `IntegraVendasConsignadoEstoque` traz o modelo deste documento sem perder dados:

- o estoque "disponível" de cada loja vai para um local **Depósito**, e o "avariado" para **Avariados**; cada vendedor ganha o seu local (vazio: o dono transfere para ele);
- o preço sai da variação e vai para o produto (o menor preço entre as variações); a variação que custava diferente guarda o `PrecoProprio`;
- cor e tamanho vazios viram nulos (a variação padrão), e a voltagem passa a fazer parte do tamanho ("Casal · 220V");
- toda venda antiga vira **crediário** e todo pagamento antigo, **dinheiro**; a frequência das parcelas continua nas datas delas.

Ela não tem volta automática (`Down` recusa): para desfazer, restaure o backup feito antes de atualizar (`deploy/backup.sh`, que o `deploy/atualizar.sh` já roda).

## Ainda não modelado
- Perfis de permissão configuráveis, tela por tela (hoje são fixos: Dono e Vendedor).
- Fornecedores e custo de compra (para margem e sugestão de compra).
- Preço diferente por região.
- Recálculo das parcelas na troca por outro produto (RN-50).
