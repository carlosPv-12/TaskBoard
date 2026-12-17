using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Tests;

/// <summary>Base de datos SQLite en memoria con dos usuarios, para probar controladores sin SQL Server.</summary>
public sealed class TestDb : IDisposable
{
    public const int Me = 1;
    public const int Other = 2;
    public static readonly TaskBoard.Api.Services.MadridClock Clock = new(TimeProvider.System);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public TestDb()
    {
        _connection.Open();
        using var db = Context();
        db.Database.EnsureCreated();
        db.Users.AddRange(
            new User { Id = Me, Email = "yo@test.local", PasswordHash = "x" },
            new User { Id = Other, Email = "otro@test.local", PasswordHash = "x" });
        db.SaveChanges();
    }

    /// <summary>Un contexto nuevo por uso, como en una petición HTTP real.</summary>
    public AppDbContext Context() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    /// <summary>Controlador autenticado como el usuario indicado.</summary>
    public T Controller<T>(Func<AppDbContext, T> create, int userId = Me) where T : ControllerBase
    {
        var controller = create(Context());
        var identity = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())], "test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    public void Dispose() => _connection.Dispose();
}
