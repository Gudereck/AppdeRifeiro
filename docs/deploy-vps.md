# Deploy na VPS

Tudo roda em Docker, com três containers:

| Container | O que faz |
|---|---|
| `postgres` | Banco. Não fica exposto na internet. |
| `api` | API .NET. Aplica as migrations sozinha ao subir. |
| `web` | Caddy: serve o front-end, repassa `/api/*` para a API e faz o HTTPS (certificado Let's Encrypt automático). |

Endereços depois de subir: o sistema em `https://SEU_DOMINIO/` e a API em `https://SEU_DOMINIO/api/...`
(ex.: `/api/saude`).

## 1. Preparar a VPS (uma vez só)

Funciona em Ubuntu/Debian. Entre na VPS por SSH e instale o Docker:

```bash
curl -fsSL https://get.docker.com | sh
```

Libere as portas 80 e 443 no firewall da VPS (e no painel do provedor, se ele tiver firewall próprio).
Com `ufw`:

```bash
ufw allow OpenSSH && ufw allow 80 && ufw allow 443 && ufw enable
```

## 2. Domínio (opcional, mas recomendado)

No painel do seu domínio, crie um registro **A** apontando para o IP da VPS
(ex.: `app.minhaloja.com.br` → `203.0.113.10`). Sem domínio, o sistema abre pelo IP, só em HTTP.

## 3. Baixar o projeto e configurar

```bash
git clone https://github.com/gudereck/appderifeiro.git /opt/appderifeiro
cd /opt/appderifeiro
cp .env.example .env
nano .env
```

No `.env` de produção:

- `POSTGRES_PASSWORD`: uma senha forte (gere com `openssl rand -base64 24`).
- `DOMINIO`: o domínio do passo 2 (ex.: `app.minhaloja.com.br`), ou vazio para usar pelo IP.
- `POSTGRES_PORT` e `ConnectionStrings__Cobranca` não são usados em produção (a API recebe a conexão
  pelo `docker-compose.prod.yml`).

> O repositório é privado? O `git clone` vai pedir login: use seu usuário do GitHub e um
> [token de acesso](https://github.com/settings/tokens) como senha, ou cadastre uma deploy key (SSH) no repositório.

## 4. Subir

```bash
docker compose -f docker-compose.prod.yml up -d --build
```

Conferir:

```bash
docker compose -f docker-compose.prod.yml ps
curl http://localhost/api/saude        # {"status":"ok"}
```

## Atualizar depois de novas mudanças

```bash
cd /opt/appderifeiro
git pull
docker compose -f docker-compose.prod.yml up -d --build
```

## Comandos úteis

```bash
# Logs (Ctrl+C para sair)
docker compose -f docker-compose.prod.yml logs -f api

# Backup do banco
docker compose -f docker-compose.prod.yml exec -T postgres \
  sh -c 'pg_dump -U "$POSTGRES_USER" "$POSTGRES_DB"' > backup-$(date +%F).sql

# Parar tudo (os dados ficam guardados nos volumes)
docker compose -f docker-compose.prod.yml down
```

## Atenção antes de abrir para clientes

- O front-end ainda usa dados de exemplo (`src/Cobranca.Web/src/data/mockData.ts`) e não chama a API.
- Ainda não existe login de verdade: a loja vem do header `X-Loja-Id`. Qualquer pessoa com o endereço
  consegue chamar a API. Até o login existir, trate o deploy como ambiente de demonstração.
