FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY publish/ .
CMD ["dotnet", "WebApp.dll", "--urls", "http://0.0.0.0:8080"]
