FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/FinDesk.Web/FinDesk.Web.csproj src/FinDesk.Web/
RUN dotnet restore src/FinDesk.Web/FinDesk.Web.csproj

COPY src/FinDesk.Web/ src/FinDesk.Web/
COPY src/FinDesk.App/Models/ src/FinDesk.App/Models/
COPY src/FinDesk.App/Data/ src/FinDesk.App/Data/
COPY src/FinDesk.App/Services/CurrencyFormatter.cs src/FinDesk.App/Services/IFinDeskService.cs src/FinDesk.App/Services/FinDeskService.cs src/FinDesk.App/Services/PdfReportExporter.cs src/FinDesk.App/Services/

RUN dotnet publish src/FinDesk.Web/FinDesk.Web.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=10000
EXPOSE 10000

ENTRYPOINT ["dotnet", "FinDesk.Web.dll"]
