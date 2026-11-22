# Vertize: sistema de vendas e cobrança

Backend (.NET 10, EF Core, PostgreSQL) do sistema para lojas que vendem de porta em porta.
As regras de negócio (RN-xx) estão no doc "Regras de negócio: Sistema de Vendas e Cobrança";
o código e os testes citam esses códigos.

Deploy na VPS (Docker): [deploy/README.md](deploy/README.md). Marca e arquivos de logo: [docs/marca](docs/marca/README.md).

A modelagem do banco (normalizada até a 3ª forma normal, com diagrama) está em [docs/modelagem-banco.md](docs/modelagem-banco.md).

## Estrutura

| Pasta | O que tem |
|---|---|
| `src/Cobranca.Domain` | Entidades e regras, sem dependência de banco (parcelas: `Servicos/CalculadoraParcelas.cs`) |
| `src/Cobranca.Infrastructure` | `CobrancaDbContext`, filtro global por loja (RN-02), migrations |
| `src/Cobranca.Api` | API ASP.NET Core |
| `tests/Cobranca.Domain.Tests` | Testes xUnit das regras |
| `tests/Cobranca.Api.Tests` | Testes de integração da API e da migration, num PostgreSQL de verdade |

## Rodar

Antes da primeira vez, crie o `.env` (ele guarda as senhas e não vai para o git):

```bash
cp .env.example .env
```

```bash
docker compose up -d
dotnet tool restore
dotnet ef database update --project src/Cobranca.Infrastructure --startup-project src/Cobranca.Api
dotnet run --project src/Cobranca.Api
dotnet test
```

Em desenvolvimento, com o banco vazio, a API cria uma loja de demonstração.
Logins: `dono@demo.com` e `vendedor@demo.com`, senha `demo1234`. A documentação OpenAPI fica em `/openapi/v1.json`.

Os testes de integração criam um banco temporário no mesmo PostgreSQL do `.env` (ou em `ConnectionStrings__CobrancaTestes`)
e o apagam no fim. Sem conexão configurada, eles são pulados.

## API

Todas as rotas, menos as de `/auth` e `/saude`, pedem o token do login no header `Authorization: Bearer <token>`.
A loja vem do token (RN-02). Erros de regra voltam como 422 com o código no campo `regra` (ex.: `"regra": "RN-04"`).

| Rota | Quem | O que faz |
|---|---|---|
| `POST /auth/login` | todos | E-mail e senha → token. Recusa usuário desativado (RN-07) e loja cancelada (RN-05) |
| `POST /auth/esqueci-senha`, `POST /auth/redefinir-senha` | todos | Link por e-mail para criar senha nova (vale 1 hora, uma vez). Responde igual exista ou não o e-mail |
| `POST /eu/senha` | todos | Trocar a própria senha (pede a atual) |
| `POST /usuarios/{id}/senha` | dono | Define uma senha nova para um vendedor |
| `GET /admin/lojas`, `GET /admin/lojas/{id}/mensalidades` | administrador | Lojas, situação e mensalidades |
| `POST /admin/lojas`, `PUT /admin/lojas/{id}`, `PUT /admin/lojas/{id}/dono` | administrador | Criar loja (com dono e plano; senha gerada se não informada) e corrigir os dados da loja e do dono |
| `POST /admin/lojas/{id}/dono/senha` | administrador | Gera uma senha nova para o dono (mostrada uma vez) |
| `POST` e `DELETE /admin/mensalidades/{id}/pagamento` | administrador | Registrar (ou desfazer) o pagamento manual de uma mensalidade |
| `POST /admin/lojas/{id}/cancelar` e `/reativar`, `PUT /admin/lojas/{id}/plano` | administrador | Cancelar, reativar e mudar o valor da mensalidade |
| `GET /eu` | todos | Usuário logado e situação da loja (se pode vender, RN-04) |
| `GET /produtos` | dono e vendedor | Catálogo com estoque disponível, avariado e alerta de reposição (RN-12). Filtros: `busca`, `categoriaId`, `somenteComEstoque`. O vendedor só vê os ativos |
| `GET /produtos/{id}`, `GET /categorias` | dono e vendedor | Consulta |
| `POST /produtos`, `PUT /produtos/{id}`, `POST /categorias` | dono | Cadastro e preço |
| `POST /produtos/{id}/desativar` e `/reativar` | dono | RN-13 |
| `POST /produtos/{id}/variacoes`, `PUT /variacoes/{id}`, `POST /variacoes/{id}/desativar` e `/reativar` | dono | Variações (cor, tamanho, voltagem), cada uma com o próprio preço |
| `POST /variacoes/{id}/entradas`, `/contagem`, `/avarias` | dono | Estoque de cada variação: entrada, contagem física (lança a diferença) e avaria (RN-48) |
| `POST /produtos/{id}/entradas`, `/contagem`, `/avarias` | dono | O mesmo, para produto que não varia |
| `GET /produtos/{id}/movimentos` | dono | Histórico do estoque |
| `GET /clientes`, `GET /clientes/{id}`, `POST /clientes`, `PUT /clientes/{id}` | dono e vendedor | O vendedor só vê e cadastra os dele (RN-16) |
| `POST /clientes/{id}/transferir` | dono | Troca o vendedor do cliente |
| `POST /vendas/simulacao` | dono e vendedor | Total, parcelas e avisos de estoque, sem gravar |
| `POST /vendas` | dono e vendedor | Cada item leva a `variacaoId` (só pode faltar em produto que não varia). Abre a venda: grava itens, parcelas e a saída do estoque juntos (RN-11). Sem estoque, passa com aviso (RN-12) |
| `GET /vendas`, `GET /vendas/{id}` | dono e vendedor | Com parcelas, pagamentos e situação calculada |
| `GET /cobrancas?ate=AAAA-MM-DD` | dono e vendedor | Parcelas em aberto até a data (padrão: hoje), das mais atrasadas primeiro |
| `POST /parcelas/{id}/pagamentos` | dono e vendedor | Pagamento total ou parcial (RN-25, RN-26) |
| `GET /usuarios`, `POST /usuarios`, `PUT /usuarios/{id}/expediente`, `POST /usuarios/{id}/desativar` e `/reativar` | dono | Equipe |
| `PUT /loja/configuracoes` | dono | Multa, juros (RN-29 a RN-31) e minutos por visita (RN-36) |

Cliente, venda e pagamento aceitam um `id` gerado no celular (RN-40). Reenviar o mesmo `id` devolve o registro já gravado
em vez de duplicar, para a sincronização poder repetir o envio sem medo.

## Provisório

- Ainda não há rotas de trocas e devoluções (seção 9) nem de rota (seção 7). Lojas novas entram pelo painel do administrador (ou pelo comando `criar-loja`).
- O token vale 12 horas; desativar um vendedor ou trocar a senha só barra o próximo login.
- Login: 10 tentativas por minuto por IP. "Esqueci a senha": 5 pedidos a cada 15 minutos por IP.
- Pagamento acima do saldo é recusado (dúvida em aberto "Pagamento a mais").
- Máximo de 12 parcelas (suposição das dúvidas em aberto).
- App do vendedor (offline): tecnologia ainda não escolhida.
