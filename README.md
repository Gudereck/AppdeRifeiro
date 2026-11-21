# Sistema de Vendas e Cobrança

Backend (.NET 10, EF Core, PostgreSQL) do sistema para lojas que vendem de porta em porta.
As regras de negócio (RN-xx) estão no doc "Regras de negócio: Sistema de Vendas e Cobrança";
o código e os testes citam esses códigos.

A modelagem do banco (normalizada até a 3ª forma normal, com diagrama) está em [docs/modelagem-banco.md](docs/modelagem-banco.md).

## Estrutura

| Pasta | O que tem |
|---|---|
| `src/Cobranca.Domain` | Entidades e regras, sem dependência de banco (parcelas: `Servicos/CalculadoraParcelas.cs`) |
| `src/Cobranca.Infrastructure` | `CobrancaDbContext`, filtro global por loja (RN-02), migrations |
| `src/Cobranca.Api` | API ASP.NET Core: rotas de cada área (contrato em [docs/api.md](docs/api.md)) |
| `src/Cobranca.Web` | Site (Vite, React, Tailwind) |
| `tests/Cobranca.Domain.Tests` | Testes xUnit das regras |
| `tests/Cobranca.Api.Tests` | Testes da API contra um PostgreSQL de verdade (precisam de `TESTES_POSTGRES`, ver [docs/api.md](docs/api.md#rodar-os-testes-da-api)) |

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

Front-end (em outro terminal; o Vite repassa `/api` para a API em `localhost:5275`):

```bash
cd src/Cobranca.Web && npm install && npm run dev
```

## Login

`POST /auth/login` com e-mail e senha devolve um token (válido por 12 horas). As outras chamadas
mandam esse token no header `Authorization: Bearer ...`, e a loja de cada consulta vem dele (RN-02).

- Senhas guardadas só como hash (RN-06). Usuário desativado (RN-07) e loja com plano cancelado (RN-05) não entram.
- No máximo 10 tentativas de login por minuto por IP, e 5 senhas erradas travam o e-mail por 15 minutos.
- O administrador do sistema fica no `.env` (`ADMIN_EMAIL` e `ADMIN_SENHA_HASH`, só o hash). Para criar:
  `dotnet run --project src/Cobranca.Api -- criar-admin` (na VPS: `deploy/criar-admin.sh`).

## Segurança

Proteções, testes e pendências em [docs/seguranca.md](docs/seguranca.md).

## Deploy (VPS)

Automático pelo GitHub Actions a cada push na `main`, depois de cadastrar os secrets da VPS.
Passo a passo em [docs/deploy-vps.md](docs/deploy-vps.md).

## Provisório

- Hoje há dois conjuntos de rotas na API, feitos em paralelo: `/telas/*` (que o site usa, um pacote por tela) e as
  rotas por área (`/clientes`, `/vendas`, `/parcelas`..., com testes, documentadas em [docs/api.md](docs/api.md)).
  Os dois gravam nas mesmas tabelas e passam pelas mesmas proteções. O ideal é o site migrar para as rotas por área.
- `dotnet run --project src/Cobranca.Api -- semente` enche um banco **vazio** com lojas de exemplo (senha `123456`).
  Nunca rode num banco com clientes de verdade.
- Multa e juros (RN-29 a RN-31) ficam só na tela: a API guarda a configuração, mas não cobra.
- Troca por outro produto não recalcula as parcelas (RN-50, TODO no domínio).
- Pagamento acima do saldo é recusado (dúvida em aberto "Pagamento a mais").
- Máximo de 12 parcelas (suposição das dúvidas em aberto).
- App do vendedor (offline): tecnologia ainda não escolhida.
