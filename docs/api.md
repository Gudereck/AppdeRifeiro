# API: contrato

Referência das rotas para quem constrói o site (`src/Cobranca.Web`) ou o app do vendedor.
O comportamento de cada rota está coberto pelos testes em `tests/Cobranca.Api.Tests`.

## Convenções

- **Endereço:** o site chama `/api/...`. O Caddy (em produção) e o Vite (em desenvolvimento) tiram o `/api`
  e repassam para a API. Nesta página as rotas aparecem sem o `/api`.
- **Login:** `POST /auth/login` devolve `{ token, expiraEm, usuario }`. Mande o token em
  `Authorization: Bearer <token>` em toda chamada. Ele vale 12 horas, mas cai antes se a pessoa for desativada,
  trocar de perfil, trocar a senha ou se a loja for cancelada. Toda resposta **401** significa "entrar de novo".
- **JSON em camelCase.** Enums como texto: `"Crediario"`, `"Pix"`, `"Vendedor"`...
- **Datas:**
  - dia: `"2026-11-21"`;
  - hora: `"08:30"`;
  - instante: ISO 8601 em UTC (`"2026-11-21T13:05:00Z"`).
  "Hoje", vencimento e atraso seguem o horário de Brasília.
- **Dinheiro:** número com no máximo 2 casas (`49.9`). Total, saldo, status e atraso **sempre** vêm calculados
  pela API. Não calcule no aparelho para gravar; calcule só para mostrar uma prévia.
- **Ids do aparelho (RN-40):** `POST /clientes`, `POST /vendas` e `POST /parcelas/{id}/pagamentos` aceitam
  `id` (UUID gerado no celular). Reenviar o mesmo pedido com o mesmo `id` não duplica: devolve o que já existe.
- **Erros:** sempre no formato ProblemDetails, com a mensagem pronta para mostrar em `detail`.

| Código | Quando |
|---|---|
| 400 | Pedido malformado (JSON inválido, campo obrigatório faltando no login) |
| 401 | Sem login ou sessão que não vale mais |
| 403 | O perfil não pode fazer isso (ex.: vendedor alterando preço) |
| 404 | Não existe **ou é de outra loja/de outro vendedor** (de propósito, para não revelar o que existe) |
| 409 | Conflito: e-mail ou CPF repetido, ou duas pessoas mexendo no mesmo registro ao mesmo tempo (tente de novo) |
| 413 | Envio grande demais (1 MB; fotos até 5 MB) |
| 422 | Regra de negócio: `detail` explica; `regra` traz o código (ex.: `"RN-26"`) quando vem do domínio |
| 429 | Muitas requisições (login: 10/min por IP e 5 senhas erradas em 15 min por e-mail; API: 300/min por IP) |

## Perfis

- **Admin:** o dono do sistema. Só as rotas `/admin/*`.
- **Dono:** tudo da própria loja.
- **Vendedor:** só os **próprios clientes** (RN-16) e o que vem deles (vendas, parcelas, visitas). Não mexe em
  preço, equipe, configurações nem estoque do depósito.

Na tabela, "Loja" quer dizer dono e vendedor (com a restrição acima) e "Dono" quer dizer só o dono.

## Rotas

### Login e conta

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `POST /auth/login` | aberta | `{ email, senha }` | `{ token, expiraEm, usuario: { id, nome, email, perfil, lojaId } }` |
| `GET /auth/eu` | logado | | `usuario` (confere a sessão; 401 se caiu) |
| `POST /conta/senha` | Loja | `{ senhaAtual, novaSenha }` (mín. 8) | igual ao login, com token novo; as outras sessões caem |

### Loja e painel

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `GET /loja` | Loja | | dados, `multaEJurosAtivos`, `percentualMulta`, `percentualJurosMensal`, `minutosPorVisita`, `chavePix`, `situacaoAssinatura`, `permiteVendas`, `assinatura` (plano, valor, próximo vencimento) |
| `PUT /loja/configuracoes` | Dono | `{ multaEJurosAtivos, percentualMulta (0 a 2), percentualJurosMensal, minutosPorVisita, chavePix }` | `GET /loja` |
| `GET /painel` | Loja | | `{ atrasado, parcelasAtrasadas, venceHoje, parcelasVencendoHoje, faltaReceber, parcelasEmAberto, jaRecebido, totalVendido, perdido, consignadosAguardandoAcerto, acertosAtrasados }`. Para o vendedor, só a carteira dele |

### Equipe

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `GET /usuarios` | Dono | | lista de usuários |
| `GET /usuarios/eu` | Loja | | o próprio usuário (partida e expediente para a rota) |
| `POST /usuarios` | Dono | `{ nome, email, senha, perfil, inicioExpediente?, fimExpediente?, partidaLatitude?, partidaLongitude?, partidaEndereco?, chavePix? }` | 201 + usuário. Vendedor ganha o próprio estoque |
| `PUT /usuarios/{id}` | Dono, ou o próprio | `{ nome, inicioExpediente, fimExpediente, partidaLatitude?, partidaLongitude?, partidaEndereco?, chavePix? }` (o vendedor não muda o nome) | usuário |
| `POST /usuarios/{id}/desativar` / `reativar` | Dono | | usuário. Desativar derruba a sessão na hora (RN-07) |
| `POST /usuarios/{id}/senha` | Dono | `{ senha }` | 204. As sessões dessa pessoa caem |

Usuário: `{ id, nome, email, perfil, ativo, inicioExpediente, fimExpediente, partidaLatitude, partidaLongitude, partidaEndereco, chavePix }`.

### Clientes

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `GET /clientes` | Loja | `?busca=` (nome, telefone, bairro, CPF) `&vendedorId=` (dono) | lista |
| `GET /clientes/{id}` | Loja | | cliente |
| `GET /clientes/{id}/creditos` | Loja | | `[{ id, valor, ocorrenciaId, usadoNaVendaId, criadoEm }]` (RN-52) |
| `POST /clientes` | Loja | `{ id?, nome, telefone, cpf?, endereco, latitude?, longitude?, vendedorId? }` (vendedor: sempre ele mesmo) | 201 + cliente |
| `PUT /clientes/{id}` | Loja | `{ nome, telefone, cpf?, endereco, latitude?, longitude? }`. Mudar o endereço apaga a localização, a não ser que venha uma nova | cliente |
| `POST /clientes/{id}/transferir` | Dono | `{ vendedorId }` | cliente |

`endereco`: `{ logradouro, numero, bairro, cidade?, uf?, complemento?, cep?, referencia? }`. Sem cidade e UF,
valem as da loja. Logradouro, número e bairro são obrigatórios (RN-14).

Cliente: `{ id, nome, telefone, cpf, endereco, latitude, longitude, vendedorId, vendedorNome, emAberto, atrasado, maiorAtrasoDias, creditoDisponivel }`.

### Catálogo

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `GET /categorias` / `POST /categorias` | Loja / Dono | `{ nome }` | `{ id, nome }` |
| `GET /produtos` | Loja | `?incluirInativos=true` | lista |
| `GET /produtos/{id}` | Loja | | produto |
| `POST /produtos` | Loja (RN-10) | `{ nome, preco, categoriaId?, fotoUrl? }` | 201 + produto |
| `PUT /produtos/{id}` | Dono | `{ nome, preco, categoriaId?, fotoUrl? }` | produto. Vendas antigas mantêm o preço (RN-17) |
| `POST /produtos/{id}/desativar` / `reativar` | Dono | | produto (RN-13) |

Produto: `{ id, nome, preco, categoriaId, categoria, fotoUrl, ativo, cadastradoPorId, estoqueDisponivel, estoqueAvariado, estoqueComigo, precisaReposicao }`.
`estoqueDisponivel` é a soma do depósito com o estoque de todos os vendedores e pode ser negativo (RN-12).
`estoqueComigo` é o do vendedor logado (null para o dono).

### Estoque

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `GET /estoque/locais` | Loja | | `[{ id, nome, tipo: Deposito\|Vendedor\|Avariados, responsavelId, ativo }]` |
| `GET /estoque/saldos` | Loja | `?localId=&produtoId=` | `[{ produtoId, produto, localId, local, saldo }]` |
| `GET /estoque/movimentos` | Dono | `?produtoId=&localId=&limite=` (até 500) | histórico |
| `POST /estoque/entradas` | Dono | `{ produtoId, localId? (depósito), quantidade }` | saldo no local |
| `POST /estoque/ajustes` | Dono | `{ produtoId, localId, quantidadeContada }` | saldo no local |
| `POST /estoque/transferencias` | Dono | `{ origemId, destinoId, itens: [{ produtoId, quantidade }] }` | `{ id }` |
| `POST /estoque/avarias` | Loja | `{ produtoId, localId?, quantidade }` (vendedor: só no próprio estoque) | saldo no local de origem |

### Vendas

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `GET /vendas` | Loja | `?clienteId=&vendedorId=&modalidade=&situacao=&desde=` | lista de vendas completas |
| `GET /vendas/{id}` | Loja | | venda |
| `POST /vendas` | Loja | ver abaixo | 201 + venda |
| `POST /vendas/{id}/acerto` | Loja | `{ itens: [{ itemVendaId, quantidadeVendida, quantidadeBrinde }], desconto, quantidadeParcelas (1), frequencia, realizadoEm?, assinaturaClienteUrl? }` | venda |
| `POST /vendas/{id}/ocorrencias` | Loja | `{ itemVendaId, tipo: Devolucao\|TrocaMesmoProduto\|TrocaOutroProduto, quantidade, comDefeito, motivo, acerto: Nenhum\|AbaterSaldo\|Estorno\|Credito, valor, produtoNovoId?, fotoUrl? }` | venda |

`POST /vendas`:

```json
{
  "id": "uuid opcional (RN-40)",
  "modalidade": "Crediario",
  "clienteId": "...",
  "vendedorId": "só o dono usa; padrão = vendedor do cliente",
  "itens": [{ "produtoId": "...", "quantidade": 2 }],
  "entrada": 50,
  "frequencia": "Mensal",
  "quantidadeParcelas": 3,
  "primeiroVencimento": "2026-12-21",
  "creditoIds": ["créditos do cliente usados como entrada (somam até a entrada)"],
  "criadaEm": "instante opcional (venda feita sem internet; nunca no futuro)",
  "assinaturaClienteUrl": "opcional"
}
```

- **Consignado:** `"modalidade": "Consignado"` e `"previsaoAcerto": "2026-12-06"`. Não tem entrada nem parcelas.
- **Preço:** não vai no pedido. Vem sempre do cadastro (RN-17), e o servidor ignora qualquer preço enviado.
- **Estoque:** a venda baixa o estoque de quem vende, ou seja, o carro do vendedor (ou o depósito, se for o dono).
- **Bloqueio:** loja com assinatura atrasada ou cancelada não vende (RN-04).

**Acerto do consignado:** o que não foi vendido nem dado de brinde volta para o estoque de quem vendeu.
O valor a pagar (vendido − desconto) vira parcela(s), e a primeira vence no dia do acerto. Só um acerto por venda.

**Ocorrências** (seção 9):
- **Mercadoria:** a devolvida volta para o estoque de quem vendeu, ou para os avariados se `comDefeito`. Na troca, o produto entregue sai do estoque de quem vendeu.
- **Dinheiro (`acerto`):**
  - `AbaterSaldo` dá desconto nas parcelas em aberto, da última para a primeira;
  - `Credito` cria crédito para o cliente (RN-52);
  - `Estorno` só registra que o dinheiro foi devolvido;
  - `Nenhum` exige `valor` 0.

Venda: `{ id, modalidade, clienteId, clienteNome, vendedorId, vendedorNome, criadaEm, entrada, previsaoAcerto, total, valorParcelado, saldo, situacao: AguardandoAcerto|Ativa|Quitada|Devolvida, dentroDoPrazoDeArrependimento, assinaturaClienteUrl, itens, parcelas, acerto }`

- item: `{ id, produtoId, nomeProduto, quantidade, precoUnitario, subtotal, quantidadeDevolvida, ocorrencias }`
- parcela: `{ id, vendaId, numero, vencimento, valor, valorPago, valorDescontado, saldo, status: Aberta|Parcial|Paga|Perdida, atrasada, diasDeAtraso, perdaRegistradaEm, pagamentos, descontos }`
- pagamento: `{ id, parcelaId, valor, forma, recebidoEm, recebidoPorId, fotoReciboUrl }`
- acerto: `{ id, realizadoEm, realizadoPorId, desconto, valorVendido, valorAPagar, eficiencia, assinaturaClienteUrl, itens: [{ itemVendaId, quantidadeVendida, quantidadeBrinde, quantidadeDevolvida }] }`

### Cobrança

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `GET /parcelas` | Loja | `?situacao=AReceber (padrão)\|Atrasadas\|VenceHoje\|Pagas\|Perdidas\|Todas&clienteId=&vendedorId=&vendaId=` | `[{ parcela, cliente: { id, nome, telefone, bairro, latitude, longitude }, vendedor: { id, nome }, venda: { id, modalidade, totalParcelas } }]`, mais atrasadas primeiro |
| `POST /parcelas/{id}/pagamentos` | Loja | `{ id?, valor, forma: Dinheiro\|Pix\|Credito\|Debito\|Cheque, recebidoEm?, fotoReciboUrl? }` | `{ parcela, situacaoVenda }` |
| `POST /parcelas/{id}/descontos` | Loja | `{ valor, motivo }` | `{ parcela, situacaoVenda }` |
| `POST /parcelas/{id}/perda` | Loja | | `{ parcela, situacaoVenda }`. Sai da cobrança e da rota |
| `DELETE /parcelas/{id}/perda` | Dono | | `{ parcela, situacaoVenda }`. Volta para a cobrança |

- **Limite do pagamento:** vai até o saldo da parcela (RN-26). Pagamento dividido em várias formas = um pedido por forma.
- **Pagamentos ao mesmo tempo na mesma parcela:** só um passa; os outros recebem 409 ou 422.
- **Multa e juros (RN-29 a RN-31):** a API não aplica nem guarda. Se a loja ativou, o site mostra o valor atualizado a partir da configuração em `GET /loja`.

### Dia a dia do vendedor

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `GET /rotas` | Loja | `?data=` (hoje) `&vendedorId=` (dono) | `{ id, vendedorId, data, geradaEm, distanciaKm, paradas: [{ id, clienteId, clienteNome, ordem, chegadaPrevista }] }` ou 404 |
| `POST /rotas` | Loja | `{ vendedorId? (dono), data, distanciaKm, paradas: [{ clienteId, chegadaPrevista }] }` | rota. Substitui a do dia (RN-38) |
| `GET /visitas` | Loja | `?clienteId=&vendedorId=&de=&ate=` | `[{ id, vendedorId, clienteId, paradaRotaId, realizadaEm, latitude, longitude, resultado, observacao, voltarEm }]` |
| `POST /visitas` | Loja | `{ clienteId, resultado: Pagou\|PagouParte\|Vendeu\|Acertou\|Ausente\|PediuPrazo\|Recusou\|Outro, latitude?, longitude?, observacao?, voltarEm? (obrigatório em PediuPrazo), paradaRotaId?, realizadaEm? }` | 201 + visita |
| `GET /lembretes` | Loja | `?todos=true&usuarioId=` (dono) | pendentes, por data |
| `POST /lembretes` | Loja | `{ quando, texto, clienteId?, parcelaId? }` | 201 + lembrete |
| `POST /lembretes/{id}/concluir` | Loja | | lembrete |
| `GET /despesas/categorias` / `POST` | Loja / Dono | `{ nome }` | `{ id, nome }` (lojas novas já têm Combustível, Alimentação, Manutenção e Outros) |
| `GET /despesas` | Loja | `?usuarioId= (dono)&de=&ate=` | `[{ id, usuarioId, categoriaId, categoria, valor, data, descricao, fotoComprovanteUrl }]` |
| `POST /despesas` | Loja | `{ categoriaId, valor, data, descricao?, fotoComprovanteUrl? }` | 201 + despesa (de quem está logado) |

A ordem das paradas é calculada no aparelho (`src/Cobranca.Web/src/services/rota.ts`) e gravada aqui. Os clientes
precisam ser do vendedor e ter localização (RN-15, RN-33), cada um uma vez (RN-34).

### Fechamento do período (conferência)

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `GET /fechamentos` | Loja | `?vendedorId=` (dono) | fechamentos |
| `GET /fechamentos/previa` | Dono | `?vendedorId=&inicio=&fim=` | `{ vendasCrediario, valorVendido, entradas, consignadosDeixados, acertos, valorAcertado, recebido, recebidoPorForma, descontos, despesas, liquido, fechamento }` |
| `POST /fechamentos` | Dono | `{ vendedorId, inicio, fim }` | 201 + o resumo |

Depois de fechado, o vendedor não lança mais nada naquele período: venda, acerto, pagamento, desconto e despesa
recebem 422.

### Fotos

| Rota | Quem | Corpo / parâmetros | Resposta |
|---|---|---|---|
| `POST /fotos/{tipo}` | Loja (produtos: só o dono) | multipart, campo `arquivo` (JPG, PNG ou WebP, até 5 MB) | `{ chave, url }` |
| `GET /fotos/{loja}/{tipo}/{arquivo}` | produto: aberta; o resto: só a própria loja | | a imagem |

`tipo`: `produtos`, `recibos`, `ocorrencias`, `despesas`, `assinaturas`. Primeiro envie a foto. Depois mande a
`url` devolvida no campo do registro: `fotoUrl` do produto, `fotoReciboUrl` do pagamento, `fotoUrl` da ocorrência,
`fotoComprovanteUrl` da despesa ou `assinaturaClienteUrl` da venda ou do acerto. Só vale a url de uma foto da
própria loja e do tipo certo; qualquer outra dá 422.

### Administrador

| Rota | Corpo / parâmetros | Resposta |
|---|---|---|
| `GET /admin/planos` / `POST /admin/planos` | `{ nome, valorMensal }` | `{ id, nome, valorMensal, ativo }` |
| `GET /admin/lojas` | | `[{ id, nomeFantasia, documento, telefone, cidade, uf, criadaEm, situacao, assinaturaId, plano, valorMensal, fimTeste, diaVencimento, proximoVencimento, ultimoPagamento, mensalidadesAtrasadas, canceladaEm, donoEmail }]` |
| `GET /admin/lojas/{id}` | | `{ loja, mensalidades: [{ id, competencia, vencimento, valor, pagaEm, atrasada }] }` |
| `POST /admin/lojas` | `{ nomeFantasia, documento (CPF/CNPJ), telefone?, cidade, uf, planoId, diasDeTeste (14), diaVencimento (1 a 28), dono: { nome, email, senha } }` | 201. Cria loja, assinatura em teste, dono, depósito, avariados e categorias de despesa |
| `POST /admin/lojas/{id}/mensalidades` | `{ ano, mes }` | 201 + mensalidade (valor do plano agora) |
| `POST /admin/mensalidades/{id}/pagamento` | `{ data? }` | mensalidade |
| `POST /admin/lojas/{id}/cancelar` | | loja. O dono e os vendedores perdem o acesso na hora (RN-05) |

## Rotas `/telas/*`

O site de hoje (`src/Cobranca.Web`) usa um outro conjunto de rotas, feito em paralelo com este:
`GET /telas/dados` traz tudo o que as telas da loja mostram, no formato de `types/domain.ts`, e as ações ficam em
`/telas/clientes`, `/telas/vendas`, `/telas/parcelas/{id}/pagamentos`, `/telas/admin/...` (ver
`src/Cobranca.Api/Telas`). As duas formas gravam nas mesmas tabelas e passam pelas mesmas proteções (login,
sessão conferida no banco, limites, registro de segurança).

Diferenças que valem saber:

- **Erros:** as rotas `/telas/*` devolvem 400 em regra quebrada; as rotas desta página, 422 com o código da regra.
- **Cobertura:** as regras de período fechado (fechamento), crédito do cliente e ocorrências só existem nas rotas desta página.
- **Testes:** os testes automáticos (`tests/Cobranca.Api.Tests`) cobrem só as rotas desta página.

O caminho recomendado é o site passar a usar estas rotas e as `/telas/*` saírem.

## Rodar os testes da API

Precisam de um PostgreSQL. O do `docker-compose.yml` serve:

```bash
docker compose up -d
TESTES_POSTGRES="Host=localhost;Port=5432;Username=cobranca;Password=SUA_SENHA_DO_ENV" dotnet test
```

Cada execução cria um banco temporário e o apaga no fim. Sem `TESTES_POSTGRES`, os testes da API são pulados.
