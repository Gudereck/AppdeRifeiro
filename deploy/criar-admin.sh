#!/usr/bin/env bash
# Cria (ou troca) o administrador do sistema NA VPS. Rodar por SSH:
#   bash ~/appderifeiro/codigo/deploy/criar-admin.sh
# Pergunta o e-mail e a senha (a senha não aparece na tela) e grava no ~/appderifeiro/.env
# só o hash da senha. Usa o próprio comando criar-admin da API, dentro do container.
set -euo pipefail

APP="$HOME/appderifeiro"
SUDO=""
if [ "$(id -u)" -ne 0 ]; then SUDO="sudo"; fi
DC="$SUDO docker compose -p appderifeiro --env-file $APP/.env -f $APP/codigo/docker-compose.prod.yml"

cd "$APP/codigo"
# O .env da VPS entra no container só durante este comando (root, porque o arquivo é só do dono).
$DC run --rm --no-deps --user root -v "$APP/.env:/app/.env" api criar-admin

echo ">> Reiniciando a API para valer o administrador novo"
$DC up -d api
