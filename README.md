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
| `src/Cobranca.Api` | API ASP.NET Core |
| `tests/Cobranca.Domain.Tests` | Testes xUnit das regras |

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

## Deploy (VPS)

Automático pelo GitHub Actions a cada push na `main`, depois de cadastrar os secrets da VPS.
Passo a passo em [docs/deploy-vps.md](docs/deploy-vps.md).

## Provisório

- A loja atual vem do header `X-Loja-Id` até o login existir.
- Pagamento acima do saldo é recusado (dúvida em aberto "Pagamento a mais").
- Máximo de 12 parcelas (suposição das dúvidas em aberto).
- App do vendedor (offline): tecnologia ainda não escolhida.
