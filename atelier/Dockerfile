FROM node:24-alpine AS ui
WORKDIR /src
COPY ui/package.json ui/package-lock.json ./
RUN npm ci
COPY ui/ ./
RUN npm run build -- --outDir /wwwroot

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS server
WORKDIR /src
COPY server/Atelier.Server/Atelier.Server.csproj ./
RUN dotnet restore
COPY server/Atelier.Server/ ./
RUN dotnet publish --no-restore -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=server /app ./
COPY --from=ui /wwwroot ./wwwroot
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "atelier.dll"]
