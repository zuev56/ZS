# cd git/ZS (FROM SOLUTION DIRECTORY!!!)
# git pull
# sudo docker buildx build --platform linux/arm64 --no-cache -t zs-vk-activity-worker -f Vk/Zs.VkActivity.Worker/Dockerfile .
# docker run -e HOSTNAME=$(hostname) --name vk-activity-worker --restart unless-stopped -v /opt/configs:/opt/configs/:ro -it zs-vk-activity-worker

FROM mcr.microsoft.com/dotnet/runtime:11.0 AS base
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Vk/Zs.VkActivity.Worker/Zs.VkActivity.Worker.csproj", "Vk/Zs.VkActivity.Worker/"]
COPY ["Common/Zs.Common.Services/Zs.Common.Services.csproj", "Common/Zs.Common.Services/"]
COPY ["Common/Zs.Common/Zs.Common.csproj", "Common/Zs.Common/"]
COPY ["Vk/Zs.VkActivity.Common/Zs.VkActivity.Common.csproj", "Vk/Zs.VkActivity.Common/"]
COPY ["Vk/Zs.VkActivity.Data/Zs.VkActivity.Data.csproj", "Vk/Zs.VkActivity.Data/"]
RUN dotnet restore "Vk/Zs.VkActivity.Worker/Zs.VkActivity.Worker.csproj"
COPY . .
WORKDIR "/src/Vk/Zs.VkActivity.Worker"
RUN dotnet build "Zs.VkActivity.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/build

FROM build AS publish
ARG BUILD_CONFIGURATION=Release
RUN dotnet publish "Zs.VkActivity.Worker.csproj" -c $BUILD_CONFIGURATION -o /app/publish /p:UseAppHost=false

FROM base AS final
USER root
# iputils-ping нужен managed-Ping .NET (System.Net.NetworkInformation.Ping):
# у непривилегированного пользователя .NET не может создать RAW-сокет и использует
# внешнюю утилиту ping (Docker не выдаёт capabilities не-root пользователям).
# Контейнер при этом работает от непривилегированного пользователя ($APP_UID, см. base).
RUN apt-get update && apt-get install -y --no-install-recommends iputils-ping && rm -rf /var/lib/apt/lists/*
USER $APP_UID
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Zs.VkActivity.Worker.dll"]
 # command-line args (global configuration path)
CMD ["/opt/configs/"]
