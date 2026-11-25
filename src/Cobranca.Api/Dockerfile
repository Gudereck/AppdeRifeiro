# Imagem da API. Construída a partir da raiz do repositório (veja deploy/docker-compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/Cobranca.Domain/Cobranca.Domain.csproj src/Cobranca.Domain/
COPY src/Cobranca.Infrastructure/Cobranca.Infrastructure.csproj src/Cobranca.Infrastructure/
COPY src/Cobranca.Api/Cobranca.Api.csproj src/Cobranca.Api/
RUN dotnet restore src/Cobranca.Api/Cobranca.Api.csproj
COPY src/Cobranca.Domain/ src/Cobranca.Domain/
COPY src/Cobranca.Infrastructure/ src/Cobranca.Infrastructure/
COPY src/Cobranca.Api/ src/Cobranca.Api/
RUN dotnet publish src/Cobranca.Api/Cobranca.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
# Fuso das lojas (vencimentos e atrasos são calculados no horário de Brasília).
ENV TZ=America/Sao_Paulo ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
# Pasta das fotos (montada como volume no docker-compose).
RUN mkdir -p /app/arquivos && chown app /app/arquivos
USER app
ENTRYPOINT ["dotnet", "Cobranca.Api.dll"]
