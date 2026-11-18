#!/usr/bin/env bash
# Cópia do banco em deploy/backups (mantém os últimos 14 dias).
# Para rodar todo dia às 3h:  (crontab -l; echo "0 3 * * * $(pwd)/backup.sh") | crontab -
set -euo pipefail
cd "$(dirname "$0")"
mkdir -p backups
ARQUIVO="backups/cobranca-$(date +%F-%H%M).sql.gz"
docker compose exec -T postgres pg_dump -U cobranca -d cobranca | gzip > "$ARQUIVO"
find backups -name 'cobranca-*.sql.gz' -mtime +14 -delete
echo "Backup salvo em deploy/$ARQUIVO"
