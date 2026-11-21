#!/usr/bin/env bash
# Roda NA VPS (Ubuntu), chamado pelo workflow .github/workflows/deploy.yml.
# Na primeira vez instala o Docker e cria o .env com uma senha aleatória para o banco.
# O código fica em ~/appderifeiro/codigo e o .env (que nunca é sobrescrito) em ~/appderifeiro/.env.
set -euo pipefail

APP="$HOME/appderifeiro"
SUDO=""
if [ "$(id -u)" -ne 0 ]; then SUDO="sudo"; fi

if ! command -v docker >/dev/null 2>&1; then
  echo ">> Instalando Docker"
  curl -fsSL https://get.docker.com | $SUDO sh
fi

# Se o firewall ufw estiver ligado, libera HTTP e HTTPS (não liga o firewall por conta própria).
if command -v ufw >/dev/null 2>&1 && $SUDO ufw status | grep -q "Status: active"; then
  $SUDO ufw allow 80/tcp >/dev/null
  $SUDO ufw allow 443 >/dev/null
fi

if [ ! -f "$APP/.env" ]; then
  echo ">> Criando $APP/.env com senha aleatória para o banco"
  umask 077
  cat > "$APP/.env" <<EOF
POSTGRES_DB=cobranca
POSTGRES_USER=cobranca
POSTGRES_PASSWORD=$(openssl rand -hex 24)
# Domínio apontado para o IP da VPS (ex.: app.minhaloja.com.br). Vazio = acesso pelo IP, só HTTP.
DOMINIO=
EOF
fi

# Variáveis que vieram depois: acrescenta as que faltam, sem mexer nas que já existem.
garantir() {
  if ! grep -q "^$1=" "$APP/.env"; then
    echo ">> Acrescentando $1 ao .env"
    printf '%s\n' "$2" >> "$APP/.env"
  fi
}
garantir JWT_CHAVE "# Chave que assina os tokens de login.
JWT_CHAVE=$(openssl rand -hex 32)"
chmod 600 "$APP/.env" # só o dono do arquivo lê as senhas e a chave

cd "$APP/codigo"
if ! grep -q "^ADMIN_SENHA_HASH=." "$APP/.env"; then
  echo ">> Aviso: administrador ainda não configurado. Na VPS, rode: bash $APP/codigo/deploy/criar-admin.sh"
fi

echo ">> Subindo containers"
$SUDO docker compose -p appderifeiro --env-file "$APP/.env" -f docker-compose.prod.yml \
  up -d --build --remove-orphans
$SUDO docker image prune -f >/dev/null

echo ">> Esperando a API responder"
for _ in $(seq 1 60); do
  if curl -fs http://localhost/api/saude; then
    echo
    echo ">> Deploy concluído"
    exit 0
  fi
  sleep 2
done

echo ">> A API não respondeu. Últimos logs:"
$SUDO docker compose -p appderifeiro --env-file "$APP/.env" -f docker-compose.prod.yml logs --tail 50
exit 1
