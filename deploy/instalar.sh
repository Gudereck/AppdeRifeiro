#!/usr/bin/env bash
# Primeira instalação (e reinstalação) na VPS. Rodar de dentro da pasta deploy:  ./instalar.sh
set -euo pipefail
cd "$(dirname "$0")"

docker compose version >/dev/null 2>&1 || { echo "Docker Compose não encontrado. Instale o Docker antes."; exit 1; }

if [ ! -f .env ]; then
  echo "Criando deploy/.env com senhas aleatórias..."
  umask 077
  cat > .env <<CONF
# Gerado por instalar.sh em $(date +%F). Guarde uma cópia em lugar seguro: sem estas senhas o banco não abre.
POSTGRES_PASSWORD=$(openssl rand -hex 24)
JWT_CHAVE=$(openssl rand -hex 32)

# ":80" = só pelo IP, sem HTTPS. Com domínio apontando para a VPS, troque por ex. app.seudominio.com.br
ENDERECO_SITE=:80
PORTA_HTTP=80
PORTA_HTTPS=443

# Endereço que vai nos links dos e-mails. Com domínio, troque por https://app.seudominio.com.br
SITE_ENDERECO=http://$(curl -4 -fsS https://ifconfig.me 2>/dev/null || hostname -I | awk '{print $1}')

# E-mail para "esqueci a senha" (veja deploy/README.md). Vazio: e-mail desligado.
EMAIL_SERVIDOR=
EMAIL_PORTA=587
EMAIL_USUARIO=
EMAIL_SENHA=
EMAIL_REMETENTE=
CONF
fi

echo "Construindo e subindo os containers (a primeira vez leva alguns minutos)..."
docker compose up -d --build

PORTA=$(grep -E '^PORTA_HTTP=' .env | cut -d= -f2); PORTA=${PORTA:-80}
echo -n "Esperando a API responder"
for _ in $(seq 1 60); do
  if curl -fsS "http://localhost:${PORTA}/api/saude" >/dev/null 2>&1; then
    echo " ok."
    echo
    IP=$(curl -4 -fsS https://ifconfig.me 2>/dev/null || hostname -I | awk '{print $1}')
    [ "$PORTA" = "80" ] && SUFIXO="" || SUFIXO=":${PORTA}"
    echo "Pronto: http://${IP}${SUFIXO}"
    echo "Próximo passo, criar a primeira loja e o dono (veja deploy/README.md):"
    echo "  docker compose exec -it api dotnet Cobranca.Api.dll criar-loja --loja \"Minha Loja\" --documento 00000000000000 \\"
    echo "      --cidade \"São Paulo\" --uf SP --dono \"Seu Nome\" --email voce@exemplo.com"
    exit 0
  fi
  echo -n "."; sleep 2
done
echo
echo "A API não respondeu em 2 minutos. Veja o log com: docker compose logs api"
exit 1
