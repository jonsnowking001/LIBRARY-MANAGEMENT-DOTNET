# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copy project file and restore dependencies
COPY ["LibraryManagementSystem/LibraryManagementSystem.csproj", "LibraryManagementSystem/"]
RUN dotnet restore "LibraryManagementSystem/LibraryManagementSystem.csproj"

# Copy application source code and publish in Release mode
COPY LibraryManagementSystem/ LibraryManagementSystem/
WORKDIR "/src/LibraryManagementSystem"
RUN dotnet publish "LibraryManagementSystem.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "LibraryManagementSystem.dll"]
