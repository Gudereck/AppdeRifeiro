#!/usr/bin/env bash
# Resumo dos eventos de segurança da API. Rodar NA VPS:
#   bash ~/appderifeiro/codigo/deploy/ver-seguranca.sh          # últimas 24 horas
#   bash ~/appderifeiro/codigo/deploy/ver-seguranca.sh 2h       # últimas 2 horas
set -euo pipefail

DESDE="${1:-24h}"
APP="$HOME/appderifeiro"
SUDO=""
if [ "$(id -u)" -ne 0 ]; then SUDO="sudo"; fi

cd "$APP/codigo"
EVENTOS=$($SUDO docker compose -p appderifeiro --env-file "$APP/.env" -f docker-compose.prod.yml \
  logs --no-log-prefix --since "$DESDE" api 2>/dev/null | grep "SEGURANCA" || true)

if [ -z "$EVENTOS" ]; then
  echo "Nenhum evento de segurança em $DESDE."
  exit 0
fi

echo "== Eventos por tipo (últimas $DESDE) =="
echo "$EVENTOS" | grep -o "SEGURANCA [a-z_]*" | sort | uniq -c | sort -rn

echo
echo "== IPs com mais eventos suspeitos =="
echo "$EVENTOS" | grep -v "login_ok" | grep -o "ip=[^ ]*" | sort | uniq -c | sort -rn | head -10

echo
echo "== E-mails com mais senhas erradas =="
echo "$EVENTOS" | grep "login_falhou" | grep -o "email=[^ ]*" | sort | uniq -c | sort -rn | head -10

echo
echo "== Últimos 15 eventos suspeitos =="
echo "$EVENTOS" | grep -v "login_ok" | tail -15
