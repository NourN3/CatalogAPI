using System;
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProductCatalog.Api.Data;
using ProductCatalog.Api.Models;
using Xunit;

namespace ProductCatalog.Tests;

public class ProductIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ProductIntegrationTests(WebApplicationFactory<Program> factory)
    {
        // Récupération de la chaîne de connexion
        // Priorité à la variable d'environnement CI
        var connectionString =
            Environment.GetEnvironmentVariable(
                "ConnectionStrings__CatalogDbConnection")
            ?? "Server=localhost,1433;Database=CatalogDb;User Id=sa;Password=Password@2026;TrustServerCertificate=True;Encrypt=False;";

        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // Suppression de la configuration précédente
                var descriptor = services.SingleOrDefault(
                    d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));

                if (descriptor != null)
                    services.Remove(descriptor);

                services.RemoveAll<AppDbContext>();
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();

                // Connexion à la vraie base SQL Server
                services.AddDbContext<AppDbContext>(options =>
                {
                    options.UseSqlServer(connectionString);
                });
            });
        });
    }

    // Test d'intégration : persistance réelle dans SQL Server
    [Fact]
    public async Task AddProduct_And_VerifyPersistenceInRealDatabase()
    {
        var client = _factory.CreateClient();

        var uniqueName = "Serveur-Rack-" +
                         Guid.NewGuid().ToString("N").Substring(0, 6);

        var product = new Product
        {
            Name = uniqueName,
            Price = 1299.99m
        };

        // 1. Insertion via l'API
        var postResponse = await client.PostAsJsonAsync(
            "/api/products",
            product);

        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);

        // 2. Vérification directe dans SQL Server
        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var persistedProduct = await db.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Name == uniqueName);

        Assert.NotNull(persistedProduct);
        Assert.Equal(uniqueName, persistedProduct.Name);
        Assert.Equal(1299.99m, persistedProduct.Price);
    }
}
