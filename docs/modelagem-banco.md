# Modelagem do banco (normalizada até a 3ª forma normal)

Banco: PostgreSQL, via EF Core. Cada regra RN-xx citada aqui está no doc "Regras de negócio: Sistema de Vendas e Cobrança".

## Resumo das decisões

| Forma normal | Problema no modelo anterior | Correção |
|---|---|---|
| 1FN: valores atômicos | `Cliente.Endereco` guardava rua, número, complemento e bairro num texto só | Endereço em colunas: `Logradouro`, `Numero`, `Complemento`, `Bairro`, `Cidade`, `UF`, `Cep`, `Referencia` |
| 1FN | Categoria do produto como texto livre (repetida e com grafias diferentes) | Tabela `Categorias` |
| 2FN: sem dependência parcial | Nenhuma violação (todas as chaves são simples) | Mantido. Itens e parcelas ganharam chaves únicas naturais (`VendaId + ProdutoId`, `VendaId + Numero`) |
| 3FN: sem dados derivados | `Parcela.ValorPago` = soma dos pagamentos | Coluna removida; calculada pelos `Pagamentos` |
| 3FN | `Venda.Status` (Ativa/Quitada/Devolvida) = derivado das parcelas e devoluções | Coluna removida; calculado |
| 3FN | `Loja.StatusAssinatura` = derivado do teste, das mensalidades e do cancelamento | Tabelas `Planos`, `Assinaturas`, `Mensalidades`; situação calculada |
| 3FN | `Produto.Estoque` e `QuantidadeAvariada` = saldos de entradas e saídas | Tabela `MovimentosEstoque`; saldo = soma dos movimentos (também vira histórico) |
| Estrutura | Administrador do sistema não cabia (todo usuário exige loja) | Tabela própria `Administradores`, fora das lojas |
| Estrutura | Nada impedia ligar uma venda a um cliente ou vendedor de outra loja | Chaves estrangeiras compostas `(LojaId, Id)` |
| Estrutura | Faltavam rota (RN-38/39) e trocas/créditos (seção 9) | `Rotas`, `ParadasRota`, `Ocorrencias`, `Creditos` |

## Desnormalizações mantidas de propósito

Cada uma tem motivo e uma trava no banco que impede que fique inconsistente.

1. **`LojaId` nas tabelas filhas** (itens, parcelas, pagamentos etc.). Daria para descobrir pela venda, mas o filtro por loja (RN-02) precisa dele em toda consulta. A trava: a chave estrangeira é composta `(LojaId, VendaId) → Vendas(LojaId, Id)`, então o banco recusa um `LojaId` diferente do pai.
2. **`ItemVenda.PrecoUnitario`**. É o preço *no momento da venda* (RN-17), um fato da venda e não uma cópia do produto.
3. **`Mensalidade.Valor`**. É o valor cobrado naquele mês. Se o preço do plano mudar, as mensalidades antigas não mudam.
4. **`Cidade` e `UF` junto do `Cep`**. Em teoria o CEP determina a cidade, mas o CEP é opcional e não temos uma tabela de CEPs. Quando tiver, isso pode ser revisto.
5. **`ParadaRota.ChegadaPrevista` e `Rota.DistanciaKm`**. São o resultado do cálculo da rota naquele dia (RN-39), guardados como foram gerados.
6. **`ProdutoId` junto de `VariacaoId`** (estoque, itens, trocas). Daria para descobrir pela variação, mas o estoque e os relatórios por produto somam por ele. A trava: a chave estrangeira é `(LojaId, ProdutoId, VariacaoId) → Variacoes(LojaId, ProdutoId, Id)`, então o banco recusa uma variação de outro produto.

## Migração dos dados do modelo anterior

A migration `ModelagemNormalizada` converte o que já estava gravado, em vez de apagar as colunas antigas
(o SQL fica em `Migrations/20261118031135_ModelagemNormalizada.Dados.cs` e há um teste em `tests/Cobranca.Api.Tests/MigracaoTests.cs`):

| Antes | Depois |
|---|---|
| `Produtos.Estoque` e `QuantidadeAvariada` | Um movimento `Ajuste` por local (Disponivel / Avariado) com o saldo antigo |
| `Clientes.Endereco` (texto único) | Vai inteiro para `Logradouro`, com `Numero` = `S/N`; o dono completa bairro e número depois |
| `Parcelas.ValorPago` maior que a soma dos pagamentos | A diferença vira um pagamento, para o saldo não mudar |
| `Pagamentos.FotoNotinhaUrl` | Copiada para `FotoReciboUrl` |
| `Vendas.Status` = Devolvida | Uma devolução (`Ocorrencias`) por item, de onde a situação passa a ser calculada |
| `Lojas.StatusAssinatura` | Uma assinatura no plano provisório "Migrado (definir plano)", que reproduz a situação: em teste por 30 dias, ativa, atrasada (com uma mensalidade vencida de valor 0) ou cancelada |
| Datas de sincronização (`CriadoEm`, `AtualizadoEm`) | Hoje (vendas e pagamentos usam a data original) |

Antes de converter, ela confere o que não dá para corrigir sozinho (o mesmo produto em dois itens da venda,
parcela com número repetido ou fora de 1 a 12, valores zerados ou negativos) e para com uma mensagem clara.
Latitude sem longitude (ou o contrário) é limpa. Lojas antigas ficam sem documento (`''`): o índice único de
`Documento` ignora vazios, para elas não colidirem.

O `Down` volta a estrutura, mas não os dados convertidos (estoque, endereço etc. voltam vazios).

## Tabelas

Toda tabela de loja tem `Id uuid` (gerado no celular quando é criado offline, RN-40), `LojaId` e uma chave alternativa `(LojaId, Id)` que as filhas usam.
Tabelas que o celular altera têm `CriadoEm`, `AtualizadoEm` e uma versão de linha (`xmin`) para a sincronização (RN-42 e RN-44).

### Plataforma (sem LojaId)

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Planos` | Nome, ValorMensal, Ativo | ValorMensal ≥ 0 |
| `Lojas` | NomeFantasia, Documento, Telefone, Cidade, UF, CriadaEm, MultaEJurosAtivos, PercentualMulta, PercentualJurosMensal, MinutosPorVisita | Documento único quando preenchido; multa 0–2% (RN-30); minutos > 0 |
| `Assinaturas` | LojaId, PlanoId, Inicio, FimTeste, DiaVencimento, CanceladaEm | Uma assinatura aberta por loja; dia 1–28 |
| `Mensalidades` | AssinaturaId, Competencia, Vencimento, Valor, PagaEm | Única por (AssinaturaId, Competencia); valor ≥ 0 |
| `Administradores` | Nome, Email, SenhaHash, Ativo | Email único |

Situação da loja (calculada, RN-03): **Cancelada** se a assinatura tem `CanceladaEm`; **EmTeste** se hoje ≤ `FimTeste`; **Atrasada** se há mensalidade vencida sem `PagaEm`; senão **Ativa**.

### Pessoas

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Usuarios` | LojaId, Nome, Email, SenhaHash, Perfil (Dono/Vendedor), Ativo, InicioExpediente, FimExpediente, PartidaLatitude, PartidaLongitude, PartidaEndereco | Email único no sistema todo (login sem escolher loja); fim do expediente > início |
| `Clientes` | LojaId, VendedorId, Nome, Telefone, Logradouro, Numero, Complemento, Bairro, Cidade, UF, Cep, Referencia, Latitude, Longitude | (LojaId, VendedorId) → Usuarios; latitude e longitude juntas ou nenhuma |

### Catálogo e estoque

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Categorias` | LojaId, Nome | Única por (LojaId, Nome) |
| `Produtos` | LojaId, CategoriaId, Nome, FotoUrl, CadastradoPorId, Ativo | O preço fica nas variações |
| `Variacoes` | LojaId, ProdutoId, Cor, Tamanho, Voltagem, Preco, Ativo | Única por (ProdutoId, Cor, Tamanho, Voltagem); Preco > 0 (RN-09); vazio = não se aplica |
| `MovimentosEstoque` | LojaId, ProdutoId, VariacaoId, Tipo, Local, Quantidade, ItemVendaId, OcorrenciaId, UsuarioId, CriadoEm | Quantidade ≠ 0; um movimento de venda por item; (LojaId, ProdutoId, VariacaoId) → Variacoes |

`Tipo`: Entrada, Venda, Devolucao, Troca, Avaria, Ajuste. `Local`: Disponivel ou Avariado (RN-48).
Estoque disponível = soma de `Quantidade` com Local = Disponivel (pode ficar negativo, RN-12), por variação.
O estoque do produto é a soma das variações.

**Variações.** O produto é o modelo (nome, categoria, foto); o que se vende e se conta no estoque é a variação:
uma combinação de cor, tamanho e voltagem, com o preço dela (ex.: "Jogo de cama · Azul · Queen" a R$ 189,90).
Todo produto tem ao menos uma; o que não varia tem uma só, a "padrão", com os três campos vazios.
Vazio (e não nulo) quer dizer "não se aplica", para o índice único comparar direito.

Quem acessa: o dono lê e altera; o **vendedor lê** o catálogo e o estoque da loja inteira (para saber o que oferecer), mas não altera preço nem estoque. As saídas por venda e as trocas que ele registra geram movimentos automaticamente.

### Vendas e cobrança

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Vendas` | LojaId, ClienteId, VendedorId, CriadaEm, Entrada, Frequencia | Entrada ≥ 0 |
| `ItensVenda` | LojaId, VendaId, ProdutoId, VariacaoId, Quantidade, PrecoUnitario | Única por (VendaId, VariacaoId); Quantidade > 0; (LojaId, ProdutoId, VariacaoId) → Variacoes |
| `Parcelas` | LojaId, VendaId, Numero, Vencimento, Valor | Única por (VendaId, Numero); Valor > 0; Numero 1–12 |
| `Pagamentos` | LojaId, ParcelaId, Valor, RecebidoEm, RecebidoPorId, FotoReciboUrl | Valor > 0 (RN-25) |

Calculados: total da venda (RN-18), valor pago e situação da parcela (RN-26/27), atraso (RN-28) e situação da venda (RN-24).

### Trocas e devoluções (seção 9)

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Ocorrencias` | LojaId, ItemVendaId, Tipo, Quantidade, ComDefeito, Motivo, ProdutoNovoId, VariacaoNovaId, PrecoNovo, Acerto, Valor, FotoUrl, RegistradaEm, RegistradaPorId | Quantidade > 0 |
| `Creditos` | LojaId, ClienteId, OcorrenciaId, Valor, UsadoNaVendaId, CriadoEm | Valor > 0 (RN-52) |

### Rota (seção 7)

| Tabela | Colunas principais | Restrições |
|---|---|---|
| `Rotas` | LojaId, VendedorId, Data, GeradaEm, DistanciaKm | Uma por (VendedorId, Data) |
| `ParadasRota` | LojaId, RotaId, ClienteId, Ordem, ChegadaPrevista | Única por (RotaId, Ordem) e por (RotaId, ClienteId) (RN-34) |

## Diagrama

```mermaid
erDiagram
    Planos ||--o{ Assinaturas : ""
    Lojas ||--o{ Assinaturas : ""
    Assinaturas ||--o{ Mensalidades : ""
    Lojas ||--o{ Usuarios : ""
    Lojas ||--o{ Categorias : ""
    Usuarios ||--o{ Clientes : "vendedor"
    Categorias ||--o{ Produtos : ""
    Produtos ||--|{ Variacoes : ""
    Variacoes ||--o{ MovimentosEstoque : ""
    Clientes ||--o{ Vendas : ""
    Usuarios ||--o{ Vendas : "vendedor"
    Vendas ||--|{ ItensVenda : ""
    Variacoes ||--o{ ItensVenda : ""
    Vendas ||--|{ Parcelas : ""
    Parcelas ||--o{ Pagamentos : ""
    ItensVenda ||--o{ Ocorrencias : ""
    ItensVenda ||--o| MovimentosEstoque : "saída"
    Ocorrencias ||--o{ MovimentosEstoque : ""
    Clientes ||--o{ Creditos : ""
    Ocorrencias ||--o| Creditos : ""
    Usuarios ||--o{ Rotas : "vendedor"
    Rotas ||--|{ ParadasRota : ""
    Clientes ||--o{ ParadasRota : ""
```

## Migration das variações (`VariacoesDeProduto`)

Cada produto que já existia vira uma variação padrão com o preço dele, e o estoque, os itens de venda e as trocas passam a apontar para ela.
Só depois a coluna de preço sai de `Produtos`. Testado num banco com vendas: total vendido, estoque e itens continuam iguais.
O `Down` devolve o preço ao produto (o menor entre as variações); ele falha de propósito se uma venda tiver duas variações do mesmo produto, que o modelo antigo não tem como guardar.
