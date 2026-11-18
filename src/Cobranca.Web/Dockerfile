# Front-end compilado e servido pelo Caddy (que também faz o HTTPS e repassa /api para a API).
# Build a partir da raiz do repositório:
#   docker build -f src/Cobranca.Web/Dockerfile .
FROM node:22-alpine AS build
WORKDIR /web
COPY src/Cobranca.Web/package.json src/Cobranca.Web/package-lock.json ./
RUN npm ci
COPY src/Cobranca.Web/ ./
RUN npm run build

FROM caddy:2-alpine
COPY deploy/Caddyfile /etc/caddy/Caddyfile
COPY --from=build /web/dist /srv
