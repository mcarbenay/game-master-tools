FROM node:24-alpine AS ui
# Aussi profond que atelier/ui, pour que les chemins vers design-system soient les mêmes.
WORKDIR /atelier/ui
COPY ui/package.json ui/package-lock.json ./
RUN npm ci
COPY ui/ ./
# Commun avec la table, en dehors de ce dossier : --build-context design=design-system
COPY --from=design . /design-system/
# Affiché en haut de chaque page : tools/version.sh
ARG VERSION=
RUN VITE_VERSION="$VERSION" npm run build -- --outDir /wwwroot

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS server
WORKDIR /src
COPY server/Viginti.Rules/Viginti.Rules.csproj Viginti.Rules/
COPY server/Atelier.Server/Atelier.Server.csproj Atelier.Server/
RUN dotnet restore Atelier.Server
COPY server/ ./
RUN dotnet publish Atelier.Server --no-restore -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=server /app ./
COPY --from=ui /wwwroot ./wwwroot
# Ouvert à tous : le compte est choisi dans compose.yaml.
RUN mkdir -m 777 /vignettes
ENV Library__Directory=/bibliotheque Library__Thumbnails=/vignettes
USER $APP_UID
EXPOSE 8080 8091
ENTRYPOINT ["dotnet", "atelier.dll"]
