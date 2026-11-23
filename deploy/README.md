# Deploy na VPS

Sobe três containers com Docker Compose:

| Container | O que é | Porta |
|---|---|---|
| `postgres` | Banco. Os dados ficam no volume `cobranca_pgdata` | nenhuma (não fica exposto na internet) |
| `api` | API .NET. Aplica as migrations sozinha ao iniciar | nenhuma (só o `web` acessa) |
| `web` | Caddy: serve o front e repassa `/api/...` para a API | 80 e 443 |

Pelo navegador: `http://IP-DA-VPS` abre o front, e `http://IP-DA-VPS/api/saude` responde a API.

> **Sem domínio não há HTTPS.** Senhas e tokens passam abertos pela rede. Use assim só para testar, sem dados reais.
> Quando tiver um domínio, siga a seção "Ligar o HTTPS".

## 1. Primeira instalação

Na VPS (Ubuntu/Debian com Docker):

```bash
# Liberar as portas no firewall, se o ufw estiver ativo
sudo ufw allow OpenSSH && sudo ufw allow 80,443/tcp

# Chave só de leitura para a VPS baixar o repositório privado
ssh-keygen -t ed25519 -f ~/.ssh/cobranca_deploy -N "" -C "vps-cobranca"
cat ~/.ssh/cobranca_deploy.pub
```

Copie a linha que apareceu e cadastre no GitHub, em **Settings → Deploy keys → Add deploy key** do repositório
(deixe "Allow write access" desmarcado). Depois, ainda na VPS:

```bash
cat >> ~/.ssh/config <<'CONF'
Host github-cobranca
  HostName github.com
  User git
  IdentityFile ~/.ssh/cobranca_deploy
CONF

git clone github-cobranca:Gudereck/AppdeRifeiro.git ~/cobranca
cd ~/cobranca
git checkout ccr-74ba1cba-r2i5rb   # até o PR ser aceito; depois use a main
cd deploy
./instalar.sh
```

O `instalar.sh` cria o `deploy/.env` com senhas aleatórias, constrói as imagens (leva alguns minutos na primeira vez),
sobe tudo e espera a API responder. **Guarde uma cópia do `deploy/.env`**: sem a senha dele, o backup não volta.

## 2. Sua conta de administrador

O painel de administrador mostra todas as lojas e as mensalidades delas. Só quem entra com uma conta de administrador vê esse painel. Donos e vendedores nunca o veem.

```bash
cd ~/cobranca/deploy
docker compose exec -it api dotnet Cobranca.Api.dll criar-admin --nome "Seu Nome" --email voce@exemplo.com
```

Depois entre no sistema com esse e-mail. O e-mail do administrador não pode ser o mesmo de um dono ou vendedor.

**Lojas.** Clique em **Nova loja**: dados da loja, nome e e-mail do dono e a mensalidade (valor, dias de teste e dia de vencimento).
Se deixar a senha vazia, o sistema gera uma e mostra **uma vez só**, com um botão para copiar a mensagem e mandar ao dono pelo WhatsApp.
Para corrigir nome, documento ou o e-mail do dono: **Detalhes → Editar dados**.

Pelo terminal também dá (faz a mesma coisa):

```bash
docker compose exec -it api dotnet Cobranca.Api.dll criar-loja \
  --loja "Nome da Loja" --documento 12345678000190 --cidade "São Paulo" --uf SP \
  --dono "Nome do Dono" --email dono@exemplo.com [--dias-teste 30] [--valor-plano 149.90]
```


**Mensalidades.** No dia 1º de cada mês, o sistema cria sozinho a mensalidade de cada loja, com vencimento no dia escolhido para a loja.
A cobrança é manual: você recebe por Pix ou boleto e clica em **Registrar pagamento** no painel.
Mensalidade vencida e não paga deixa a loja **atrasada**: a equipe continua cobrando, mas não registra vendas novas.
Em **Detalhes**, você vê o histórico, desfaz um pagamento registrado por engano e cancela ou reativa a loja.
Para mudar o valor, clique no valor da mensalidade (vale a partir da próxima gerada).

## 3. E-mail para "esqueci a senha"

Sem e-mail configurado, o link de "esqueci a senha" não é enviado. Até lá, o dono pode definir uma senha nova para um vendedor na aba Vendedores. Para qualquer conta, você também pode trocar a senha na VPS:

```bash
docker compose exec -it api dotnet Cobranca.Api.dll redefinir-senha --email pessoa@exemplo.com
```

Para ligar o e-mail, preencha no `deploy/.env`:

```bash
SITE_ENDERECO=http://IP-DA-VPS        # ou https://app.seudominio.com.br; vai no link do e-mail
EMAIL_SERVIDOR=smtp.gmail.com
EMAIL_PORTA=587
EMAIL_USUARIO=sua-conta@gmail.com
EMAIL_SENHA=senha-de-app               # no Gmail: Conta Google > Segurança > Senhas de app
EMAIL_REMETENTE=sua-conta@gmail.com
```

Depois rode `docker compose up -d` para valer. Qualquer serviço de envio com SMTP funciona: Gmail, Brevo, Zoho, Amazon SES.
Para não cair no spam, o ideal é um serviço de envio com o seu domínio. Com o Gmail funciona, mas para poucos envios por dia.
Se o `.env` foi criado antes desta versão, as linhas acima não estão nele: acrescente-as no fim do arquivo.

## 4. Rotina

```bash
cd ~/cobranca/deploy
./atualizar.sh                 # faz backup, baixa a versão nova do git e reconstrói
./backup.sh                    # backup na hora, em deploy/backups (guarda 14 dias)
docker compose logs -f api     # acompanhar o log da API
docker compose ps              # ver se está tudo de pé
```

Backup automático todo dia às 3h:

```bash
(crontab -l 2>/dev/null; echo "0 3 * * * $HOME/cobranca/deploy/backup.sh >> $HOME/cobranca/deploy/backups/log.txt 2>&1") | crontab -
```

Os backups ficam na própria VPS. Se ela for perdida, eles vão junto: copie-os de vez em quando para outro lugar.

Para voltar um backup (apaga o banco atual):

```bash
docker compose exec -T postgres psql -U cobranca -d postgres -c 'DROP DATABASE cobranca WITH (FORCE)' -c 'CREATE DATABASE cobranca'
gunzip -c backups/ARQUIVO.sql.gz | docker compose exec -T postgres psql -U cobranca -d cobranca
docker compose restart api
```

## Ligar o HTTPS

1. No painel do domínio, crie um registro **A** apontando para o IP da VPS (ex.: `app.seudominio.com.br`).
2. No `deploy/.env`, troque `ENDERECO_SITE=:80` por `ENDERECO_SITE=app.seudominio.com.br`.
3. Rode `docker compose up -d`. O Caddy emite e renova o certificado sozinho (as portas 80 e 443 precisam estar abertas).

Para o domínio principal mostrar a página de apresentação (`deploy/site`), aponte também os registros **@** e **www** para a VPS e acrescente no `.env`:

```
SITE_PRINCIPAL=seudominio.com.br, www.seudominio.com.br
```

## Problemas comuns

| Sintoma | O que fazer |
|---|---|
| `port is already allocated` na porta 80 | Outro serviço usa a porta. Troque `PORTA_HTTP=8080` no `deploy/.env` e acesse `http://IP:8080` |
| A API não sobe | `docker compose logs api`. Falta de `JWT_CHAVE` ou erro de migration aparecem ali |
| `Permission denied (publickey)` no `git clone` | A deploy key não foi cadastrada no repositório certo |
