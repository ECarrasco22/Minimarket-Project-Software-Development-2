# ---- 1. Compilar: esta imagen trae el SDK de .NET ----
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS compilar
WORKDIR /codigo

COPY . .
RUN dotnet publish MiniMarket.Web/MiniMarket.Web.csproj -c Release -o /salida

# ---- 2. Ejecutar: solo lo necesario para correr la aplicación ----
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=compilar /salida .

# El puerto donde escucha la aplicación
ENV ASPNETCORE_HTTP_PORTS=8080
# Vercel recibe el https y nos pasa la dirección real del visitante
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

# Sin permisos de administrador dentro del contenedor
USER $APP_UID
ENTRYPOINT ["dotnet", "MiniMarket.Web.dll"]
