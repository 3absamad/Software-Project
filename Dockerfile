FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY PayLink/PayLink.csproj PayLink/
RUN dotnet restore PayLink/PayLink.csproj
COPY PayLink/ PayLink/
RUN dotnet publish PayLink/PayLink.csproj -c Release --no-restore -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 8080
RUN mkdir -p /app/settlements && chown app:app /app/settlements
USER app
ENTRYPOINT ["dotnet", "PayLink.dll"]
