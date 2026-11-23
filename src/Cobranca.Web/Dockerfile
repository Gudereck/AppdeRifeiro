# Imagem do front: compila com Node e serve com Caddy, que também repassa /api para a API.
# Construída a partir da raiz do repositório (veja deploy/docker-compose.yml).
FROM node:22-alpine AS build
WORKDIR /web
COPY src/Cobranca.Web/package.json src/Cobranca.Web/package-lock.json ./
RUN npm ci
COPY src/Cobranca.Web/ ./
RUN npm run build

FROM caddy:2-alpine
COPY deploy/Caddyfile /etc/caddy/Caddyfile
COPY --from=build /web/dist /srv
COPY deploy/site /site
