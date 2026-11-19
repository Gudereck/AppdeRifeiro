# Deploy na VPS

Tudo roda em Docker, com três containers:

| Container | O que faz |
|---|---|
| `postgres` | Banco. Não fica exposto na internet. |
| `api` | API .NET. Aplica as migrations sozinha ao subir. |
| `web` | Caddy: serve o front-end, repassa `/api/*` para a API e, com domínio, faz o HTTPS (Let's Encrypt automático). |

Sem domínio, o sistema abre em `http://IP_DA_VPS/` e a API em `http://IP_DA_VPS/api/...` (ex.: `/api/saude`).

## Deploy automático (GitHub Actions)

A cada push na `main`, o workflow `.github/workflows/deploy.yml` envia o código para a VPS por SSH
e roda `deploy/remote-deploy.sh` lá. Na primeira vez, esse script instala o Docker e cria o
`~/appderifeiro/.env` com uma senha aleatória para o banco. Não precisa instalar nada na VPS à mão.

Na VPS, o código fica em `~/appderifeiro/codigo` (substituído a cada deploy) e o `.env` em
`~/appderifeiro/.env` (criado uma vez; depois o deploy só acrescenta variáveis novas, sem mudar as que existem).
Lá ficam a senha do banco, a chave dos tokens de login (`Jwt__Chave`) e o `SEMEAR_DEMO`.

### Configuração (uma vez só)

**1. Criar uma chave SSH só para o deploy.** No seu computador (Linux, Mac ou PowerShell do Windows):

```bash
ssh-keygen -t ed25519 -f deploy_vps -N "" -C "deploy github"
```

Isso cria `deploy_vps` (chave privada) e `deploy_vps.pub` (chave pública).

**2. Autorizar a chave na VPS.** Use o usuário com que você já entra (de preferência `root`):

```bash
ssh-copy-id -i deploy_vps.pub root@IP_DA_VPS
```

Sem `ssh-copy-id` (Windows): entre na VPS e cole o conteúdo de `deploy_vps.pub` numa linha nova de
`~/.ssh/authorized_keys`.

Teste: `ssh -i deploy_vps root@IP_DA_VPS` deve entrar sem pedir senha.

**3. Cadastrar os secrets no GitHub.** No repositório: **Settings → Secrets and variables → Actions →
New repository secret**:

| Nome | Valor |
|---|---|
| `VPS_HOST` | IP da VPS |
| `VPS_USER` | `root` (ou o usuário do passo 2) |
| `VPS_SSH_KEY` | conteúdo inteiro do arquivo `deploy_vps` (a chave **privada**, incluindo as linhas `-----BEGIN` e `-----END`) |
| `VPS_PORT` | só se o SSH não estiver na porta 22 |
| `VPS_KNOWN_HOSTS` | recomendado: a identidade da VPS, saída de `ssh-keyscan IP_DA_VPS` rodado no seu computador. Garante que o deploy só manda o código para a sua VPS |

Depois disso, apague o `deploy_vps` do seu computador ou guarde-o num lugar seguro.

> Usuário que não é `root`: ele precisa de `sudo` sem senha, porque o script usa `sudo` para o Docker.

**4. Liberar as portas 80 e 443** no firewall do painel do provedor da VPS, se ele tiver um.
Se o `ufw` estiver ligado na VPS, o script libera essas portas sozinho.

**5. Rodar.** Faça um push na `main` ou abra **Actions → Deploy VPS → Run workflow**.
O primeiro deploy demora mais (instala o Docker e compila tudo). Abra `http://IP_DA_VPS/` no navegador.

> VPS com 1 GB de RAM ou menos pode ficar sem memória ao compilar a API. Se o deploy falhar
> por isso, crie um swap de 2 GB na VPS.

## Deploy manual (sem GitHub Actions)

Na VPS:

```bash
curl -fsSL https://get.docker.com | sh
git clone https://github.com/gudereck/appderifeiro.git /opt/appderifeiro
cd /opt/appderifeiro
cp .env.example .env
nano .env    # troque POSTGRES_PASSWORD; DOMINIO vazio = acesso pelo IP
docker compose -f docker-compose.prod.yml up -d --build
```

## HTTPS (importante)

Sem domínio, o site funciona só em HTTP, e senha e sessão trafegam sem criptografia. As opções (domínio próprio ou
o gratuito sslip.io) estão em [docs/seguranca.md](seguranca.md#https-o-ponto-que-falta).

## Colocar um domínio depois

1. No painel do domínio, crie um registro **A** apontando para o IP da VPS.
2. Na VPS, edite `~/appderifeiro/.env` e preencha `DOMINIO=app.seudominio.com.br`.
3. Rode o workflow de novo. O Caddy emite o certificado HTTPS sozinho.

## Comandos úteis (na VPS, deploy automático)

```bash
cd ~/appderifeiro/codigo
DC="docker compose -p appderifeiro --env-file ../.env -f docker-compose.prod.yml"

$DC ps                 # estado dos containers
$DC logs -f api        # logs da API (Ctrl+C para sair)

# Resumo dos eventos de segurança (senhas erradas, bloqueios, acessos negados...)
bash ~/appderifeiro/codigo/deploy/ver-seguranca.sh

# Backup do banco
$DC exec -T postgres sh -c 'pg_dump -U "$POSTGRES_USER" "$POSTGRES_DB"' > ~/backup-$(date +%F).sql
```

## Contas e administrador

Com `SEMEAR_DEMO=true` (o padrão gerado pelo deploy), a API cria as contas de demonstração que aparecem na
tela de login, todas com a senha `123456`, inclusive `admin@rotacred.com.br`.

Para criar o seu administrador, acrescente ao `~/appderifeiro/.env` e rode o deploy de novo:

```bash
Admin__Email=voce@seudominio.com.br
Admin__Senha=uma-senha-forte
```

Ele só é criado se ainda não existir; mudar a senha no `.env` depois não muda a senha no banco.

## Atenção antes de abrir para clientes

- As telas ainda mostram dados de exemplo (`src/Cobranca.Web/src/data/mockData.ts`); só o login usa a API.
- Troque para `SEMEAR_DEMO=false` e apague as contas de demonstração: com elas, qualquer pessoa entra
  como administrador com a senha `123456`.
- Sem domínio não há HTTPS: o tráfego vai sem criptografia.
