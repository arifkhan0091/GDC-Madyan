# Build Stage
FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project file and restore dependencies
COPY ["CollegeMS.csproj", "./"]
RUN dotnet restore "CollegeMS.csproj"

# Copy all source files and publish
COPY . .
RUN dotnet publish "CollegeMS.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime Stage
FROM --platform=linux/amd64 mcr.microsoft.com/dotnet/aspnet:10.0 AS final
USER root

# Install native dependencies required by QuestPDF / SkiaSharp on Linux (prevents SIGSEGV 139)
RUN apt-get update && apt-get install -y --no-install-recommends \
    libfontconfig1 \
    libfreetype6 \
    fonts-dejavu-core \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

# Render environment configurations & fixes for Exit Code 139 (SIGSEGV)
ENV DOTNET_EnableWriteXorExecute=0
ENV DOTNET_gcServer=0
ENV ASPNETCORE_URLS=http://+:10000
EXPOSE 10000

ENTRYPOINT ["dotnet", "CollegeMS.dll"]
