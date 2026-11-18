#!/usr/bin/env bash
# Atualiza para a versão mais nova do git. O banco é migrado sozinho quando a API sobe.
set -euo pipefail
cd "$(dirname "$0")"
./backup.sh
git pull --ff-only
docker compose up -d --build
docker image prune -f >/dev/null
echo "Atualizado. Log da API: docker compose logs -f api"
