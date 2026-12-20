# Build stage
FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY income_verifier/income_verifier.csproj income_verifier/
RUN dotnet restore income_verifier/income_verifier.csproj

COPY income_verifier/ income_verifier/
RUN dotnet publish income_verifier/income_verifier.csproj -c Release -o /app/publish --no-restore

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:9.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "income_verifier.dll"]
