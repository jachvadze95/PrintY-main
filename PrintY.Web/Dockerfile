#See https://aka.ms/customizecontainer to learn how to customize your debug container and how Visual Studio uses this Dockerfile to build your images for faster debugging.

FROM mcr.microsoft.com/dotnet/aspnet:7.0 AS base
WORKDIR /app
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:7.0 AS build
WORKDIR /src
COPY ["PrintY.Web/PrintY.Web.csproj", "PrintY.Web/"]
RUN dotnet restore "PrintY.Web/PrintY.Web.csproj"
COPY . .
WORKDIR "/src/PrintY.Web"
RUN dotnet build "PrintY.Web.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "PrintY.Web.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "PrintY.Web.dll"]