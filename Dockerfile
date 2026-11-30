# Build Stage
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project file and restore dependencies
COPY ["CollegeMS.csproj", "./"]
RUN dotnet restore "CollegeMS.csproj"

# Copy all source files and publish
COPY . .
RUN dotnet publish "CollegeMS.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime Stage
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

# Default port for Render (Render passes PORT environment variable)
ENV ASPNETCORE_URLS=http://+:10000
EXPOSE 10000

ENTRYPOINT ["dotnet", "CollegeMS.dll"]
