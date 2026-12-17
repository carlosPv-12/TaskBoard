using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Auth;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Mcp;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

/// <summary>Reloj de mentira: la hora solo cambia cuando la prueba quiere.</summary>
public sealed class FakeTime(DateTime utc) : TimeProvider
{
    public DateTime Utc { get; set; } = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
    public override DateTimeOffset GetUtcNow() => new(Utc);
}

public class ApiTokenTests : IDisposable
{
    private readonly TestDb _db = new();
    private readonly FakeTime _time = new(new DateTime(2026, 12, 17, 10, 0, 0));

    public void Dispose() => _db.Dispose();

    private ApiTokenService Service() => new(_db.Context(), new MadridClock(_time));

    [Fact]
    public async Task Token_has_prefix_and_only_its_hash_is_stored()
    {
        var (entity, token) = await Service().CreateAsync(TestDb.Me, "Claude", [ApiScopes.GymRead], 30);

        Assert.StartsWith("tb_pat_", token);
        Assert.Equal(token[..12], entity.Prefix);
        Assert.Equal(ApiTokenService.Hash(token), _db.Context().ApiTokens.Single().TokenHash);
        Assert.NotNull(await Service().ValidateAsync(token, "1.2.3.4"));
    }

    [Fact]
    public async Task Expired_revoked_or_altered_tokens_are_rejected()
    {
        var (_, expiring) = await Service().CreateAsync(TestDb.Me, "Uno", [ApiScopes.GymRead], 30);
        var (revoked, revokedToken) = await Service().CreateAsync(TestDb.Me, "Dos", [ApiScopes.GymRead], 365);

        Assert.Null(await Service().ValidateAsync(expiring + "x", null));
        Assert.Null(await Service().ValidateAsync("eyJhbGciOiJIUzI1NiJ9.e30.x", null));

        using (var context = _db.Context())
        {
            await ApiTokenService.RevokeAllAsync(context, TestDb.Other, _time.Utc);
            context.ApiTokens.Single(t => t.Id == revoked.Id).RevokedAt = _time.Utc;
            await context.SaveChangesAsync();
        }

        Assert.Null(await Service().ValidateAsync(revokedToken, null));
        Assert.NotNull(await Service().ValidateAsync(expiring, null));

        _time.Utc = _time.Utc.AddDays(30);
        Assert.Null(await Service().ValidateAsync(expiring, null));
    }

    [Fact]
    public async Task Controller_validates_input_and_hides_other_users_tokens()
    {
        var clock = new MadridClock(_time);
        ApiTokensController Controller(int user) =>
            _db.Controller(c => new ApiTokensController(c, new ApiTokenService(c, clock), clock), user);

        var badDays = await Controller(TestDb.Me).Create(new() { Name = "x1", Scopes = [ApiScopes.GymRead], Days = 7 });
        Assert.IsType<BadRequestObjectResult>(badDays.Result);
        var badScope = await Controller(TestDb.Me).Create(new() { Name = "x1", Scopes = ["admin"], Days = 30 });
        Assert.IsType<BadRequestObjectResult>(badScope.Result);

        var created = await Controller(TestDb.Me).Create(new() { Name = "Claude", Scopes = [ApiScopes.GymRead], Days = 30 });
        var id = Assert.IsType<CreatedApiTokenDto>(Assert.IsType<OkObjectResult>(created.Result).Value).Id;

        Assert.IsType<NotFoundResult>(await Controller(TestDb.Other).Revoke(id));
        Assert.IsType<NoContentResult>(await Controller(TestDb.Me).Revoke(id));
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("https://claude.ai", true)]
    [InlineData("https://claude.com", true)]
    [InlineData("https://claude.ai.evil.example", false)]
    [InlineData("http://claude.ai", false)]
    [InlineData("null", false)]
    public void Origin_is_restricted_to_claude(string? origin, bool allowed) =>
        Assert.Equal(allowed, OriginGuard.IsAllowed(origin));

    [Fact]
    public void Clock_uses_Madrid_in_winter_and_summer()
    {
        var clock = new MadridClock(new FakeTime(new DateTime(2026, 12, 17, 23, 30, 0)));

        Assert.Equal(new DateOnly(2026, 12, 18), clock.Today); // 00:30 en Madrid
        Assert.Equal(new DateTime(2027, 7, 1, 7, 0, 0), clock.ToUtc(new DateTime(2027, 7, 1, 9, 0, 0)));
        // La noche del cambio de marzo las 02:30 no existen
        Assert.Equal(new DateTime(2027, 3, 28, 1, 30, 0), clock.ToUtc(new DateTime(2027, 3, 28, 2, 30, 0)));
    }
}
