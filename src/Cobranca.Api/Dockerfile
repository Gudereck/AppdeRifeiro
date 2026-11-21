# Imagem da API. Build a partir da raiz do repositório:
#   docker build -f src/Cobranca.Api/Dockerfile .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Cobranca.Domain/Cobranca.Domain.csproj src/Cobranca.Domain/
COPY src/Cobranca.Infrastructure/Cobranca.Infrastructure.csproj src/Cobranca.Infrastructure/
COPY src/Cobranca.Api/Cobranca.Api.csproj src/Cobranca.Api/
RUN dotnet restore src/Cobranca.Api/Cobranca.Api.csproj
COPY src/ src/
# Release, sem símbolos de depuração (.pdb) na imagem de produção
RUN dotnet publish src/Cobranca.Api/Cobranca.Api.csproj -c Release -o /app --no-restore -p:DebugType=None -p:DebugSymbols=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# Biblioteca que o driver do PostgreSQL procura ao conectar (sem ela, aparece um erro no log).
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
# Pasta das fotos (volume no docker-compose.prod.yml), com dono = usuário da API.
RUN mkdir -p /var/rotacred/fotos && chown app:app /var/rotacred/fotos
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER app
ENTRYPOINT ["dotnet", "Cobranca.Api.dll"]
