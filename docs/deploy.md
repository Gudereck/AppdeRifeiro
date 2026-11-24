# Deploy na VPS (produção)

Roteiro para atualizar a produção depois de puxar o código novo do GitHub.
**A API não aplica as migrations sozinha**: o banco precisa ser atualizado à parte (passo 4), antes de reiniciar a API.

## O que nunca vai para a produção

- **Modo demonstração e contas de exemplo** (senha `123456`): só existem em desenvolvimento (`npm run dev`).
  O pacote de produção (`npm run build`) não traz os dados de exemplo nem o código da demonstração.
- **Comando `semente`**: recusa rodar fora de `ASPNETCORE_ENVIRONMENT=Development`.
- **Testes** (`tests/`): não são publicados.

Na VPS, a API precisa rodar com `ASPNETCORE_ENVIRONMENT=Production` (ou sem a variável, que equivale a Production).

## 1. Conferir o PostgreSQL

A migration das variações usa um índice `NULLS NOT DISTINCT`, que exige **PostgreSQL 15 ou mais novo**.

```bash
psql "$CONEXAO" -c "select version();"
```

Se for 14 ou mais antigo, **pare aqui**: é preciso atualizar o PostgreSQL ou ajustar a migration antes.

## 2. Backup do banco (obrigatório)

```bash
pg_dump "$CONEXAO" -Fc -f "backup-$(date +%Y%m%d-%H%M).dump"
```

Guarde também a pasta das fotos (`FOTOS_PASTA` no `.env`; sem ela, `dados/fotos` na pasta do projeto).

## 3. Atualizar o código

```bash
git pull
```

## 4. Atualizar o banco (migrations)

Opção A, se a VPS tem o SDK do .NET:

```bash
dotnet tool restore
dotnet ef database update --project src/Cobranca.Infrastructure --startup-project src/Cobranca.Api
```

Opção B, sem SDK na VPS: gere o script num computador com o SDK e aplique com `psql`.
O script é idempotente (cada migration só roda se ainda não rodou) e vai inteiro numa transação.

```bash
dotnet ef migrations script --idempotent --project src/Cobranca.Infrastructure --startup-project src/Cobranca.Api -o migracoes.sql
psql "$CONEXAO" -v ON_ERROR_STOP=1 -f migracoes.sql
```

Migrations desta atualização:
- `IdsDaPlataformaGeradosNoCodigo`: não muda tabela nenhuma.
- `VariacoesDeProduto`: cria a tabela `Variacoes`, cria uma variação "padrão" para cada produto existente
  (com o mesmo Id) e liga itens de venda, movimentos de estoque e trocas à variação. Nenhum dado é apagado.

## 5. Publicar a API e o front-end

```bash
dotnet publish src/Cobranca.Api -c Release -o <pasta-da-api>
cd src/Cobranca.Web && npm ci && npm run build   # gera src/Cobranca.Web/dist
```

Reinicie a API do jeito que ela roda na VPS (serviço do systemd, Docker etc.) e sirva o `dist` novo.

## 6. Conferir

```bash
curl -s https://<seu-dominio>/api/saude   # {"status":"ok"}
```

Depois entre com a sua conta de administrador e com uma conta de loja, e confira o painel e a rota.

## Se der errado

1. Volte o código: `git checkout <commit-anterior>` e publique de novo.
2. Se a migration já tiver rodado, restaure o backup:

```bash
pg_restore --clean --if-exists -d "$CONEXAO" backup-AAAAMMDD-HHMM.dump
```
