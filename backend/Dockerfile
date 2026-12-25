FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY *.csproj ./
RUN dotnet restore -r linux-x64 -p:PublishReadyToRun=true
COPY . ./
# ReadyToRun：預先編譯成機器碼，減少休眠喚醒時的 JIT 時間（免費方案 CPU 很少，差異明顯）
RUN dotnet publish -c Release -r linux-x64 --self-contained false -p:PublishReadyToRun=true -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# 拍照辨識 ISBN 用（套件已包含英文語言資料）
RUN apt-get update && apt-get install -y --no-install-recommends tesseract-ocr && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 10000
CMD ["sh", "-c", "exec env ASPNETCORE_URLS=http://+:${PORT:-10000} dotnet backend.dll"]
