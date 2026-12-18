using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Mcp;
using TaskBoard.Api.Migrations;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

/// <summary>«Terminar ejercicio»: hecho, saltado y reabrir; el resumen y el conector lo distinguen; sin conexión no duplica.</summary>
public class ExerciseStatusTests
{
    private static WorkoutSessionsController Api(TestDb db, int user = TestDb.Me) =>
        db.Controller(c => new WorkoutSessionsController(c, TestDb.Clock), user);

    private static int Exercise(TestDb db, string name)
    {
        using var c = db.Context();
        var e = new Exercise { Name = name, MuscleGroup = "Pecho", UserId = TestDb.Me };
        c.Exercises.Add(e);
        c.SaveChanges();
        return e.Id;
    }

    /// <summary>Un entreno en curso con cuatro ejercicios: sin tocar, a medias, para terminar y para saltar.</summary>
    private static async Task<(int Session, int[] Items)> Started(TestDb db)
    {
        var ids = new[] { "Banca", "Remo", "Press militar", "Curl" }.Select(n => Exercise(db, n)).ToArray();
        var dto = new OfflineSessionDto
        {
            Date = TestDb.Clock.Today,
            Exercises = ids.Select((id, i) => new OfflineExerciseDto
            {
                ExerciseId = id,
                Sets = i == 1 || i == 2 ? [new() { Weight = 50, Reps = 8 }, new() { Weight = 50, Reps = 8 }] : []
            }).ToList()
        };
        var result = await Api(db).SyncOffline("0f1c3a52-7d4e-4b59-9a31-5a2f0c1d8e77", dto);
        var body = (WorkoutSessionDto)Assert.IsType<OkObjectResult>(result.Result).Value!;
        return (body.Id, body.Exercises.OrderBy(e => e.Order).Select(e => e.Id).ToArray());
    }

    private static async Task<SessionExerciseDto> Set(TestDb db, int session, int item, ExerciseStatus status, int user = TestDb.Me)
    {
        var result = await Api(db, user).SetExerciseStatus(session, item, new SetExerciseStatusDto { Status = status });
        return (SessionExerciseDto)Assert.IsType<OkObjectResult>(result.Result).Value!;
    }

    [Fact]
    public async Task Terminar_saltar_y_reabrir_cambia_el_estado_y_es_idempotente()
    {
        using var db = new TestDb();
        var (session, items) = await Started(db);

        var done = await Set(db, session, items[2], ExerciseStatus.Done);
        Assert.Equal(ExerciseStatus.Done, done.Status);
        Assert.NotNull(done.CompletedAt);

        var again = await Set(db, session, items[2], ExerciseStatus.Done);
        Assert.Equal(done.CompletedAt, again.CompletedAt); // repetirlo no mueve la hora

        var skipped = await Set(db, session, items[3], ExerciseStatus.Skipped);
        Assert.Equal(ExerciseStatus.Skipped, skipped.Status);

        var reopened = await Set(db, session, items[2], ExerciseStatus.Pending);
        Assert.Equal((ExerciseStatus.Pending, null), (reopened.Status, reopened.CompletedAt));
        Assert.Equal(2, reopened.Sets.Count); // reabrir no toca las series
    }

    [Fact]
    public async Task No_se_cambia_el_estado_de_un_entreno_terminado_ni_de_otro_usuario()
    {
        using var db = new TestDb();
        var (session, items) = await Started(db);

        var other = await Api(db, TestDb.Other).SetExerciseStatus(session, items[0], new SetExerciseStatusDto { Status = ExerciseStatus.Done });
        Assert.IsType<NotFoundResult>(other.Result);

        await Api(db).Finish(session, new FinishSessionDto());
        var late = await Api(db).SetExerciseStatus(session, items[0], new SetExerciseStatusDto { Status = ExerciseStatus.Done });
        Assert.IsType<ConflictObjectResult>(late.Result);
    }

    [Fact]
    public async Task El_resumen_distingue_hechos_a_medias_saltados_y_sin_tocar()
    {
        using var db = new TestDb();
        var (session, items) = await Started(db);
        await Set(db, session, items[2], ExerciseStatus.Done);
        await Set(db, session, items[3], ExerciseStatus.Skipped);

        var result = await Api(db).Finish(session, new FinishSessionDto());
        var summary = (SessionSummaryDto)Assert.IsType<OkObjectResult>(result.Result).Value!;

        Assert.Equal((1, 1, 1, 1), (summary.Exercises.Done, summary.Exercises.Partial, summary.Exercises.Skipped, summary.Exercises.Untouched));
        Assert.Equal(["Remo"], summary.Exercises.PartialNames);
        Assert.Equal(["Curl"], summary.Exercises.SkippedNames);
    }

    [Fact]
    public async Task El_conector_devuelve_el_estado_de_cada_ejercicio()
    {
        using var db = new TestDb();
        var (session, items) = await Started(db);
        await Set(db, session, items[2], ExerciseStatus.Done);
        await Set(db, session, items[3], ExerciseStatus.Skipped);

        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, TestDb.Me.ToString())], "test"));
        var tools = new GymTools(db.Context(), TestDb.Clock);
        var json = JsonSerializer.Serialize(await tools.Sessions(principal, TestDb.Clock.Today.AddDays(-1), TestDb.Clock.Today));

        var states = JsonDocument.Parse(json).RootElement[0].GetProperty("ejercicios").EnumerateArray()
            .Select(e => $"{e.GetProperty("nombre").GetString()}={e.GetProperty("estado").GetString()}").ToList();
        Assert.Equal(["Banca=pendiente", "Remo=a medias", "Press militar=hecho", "Curl=saltado"], states);
    }

    [Fact]
    public async Task La_migracion_deja_hechos_los_ejercicios_con_series_y_pendientes_los_demas()
    {
        using var db = new TestDb();
        var (session, items) = await Started(db); // items[1] y [2] con series, [0] y [3] sin ellas

        // Como estaban los entrenos antiguos: la columna nueva a 0 en todos
        using (var c = db.Context())
        {
            await c.Database.ExecuteSqlRawAsync("UPDATE SessionExercises SET Status = 0, CompletedAt = NULL");
            await c.Database.ExecuteSqlRawAsync(SessionExerciseState.BackfillSql);
        }

        using var check = db.Context();
        var rows = await check.SessionExercises.AsNoTracking().OrderBy(e => e.Order).ToListAsync();
        Assert.Equal([ExerciseStatus.Pending, ExerciseStatus.Done, ExerciseStatus.Done, ExerciseStatus.Pending], rows.Select(r => r.Status));
        Assert.All(rows.Where(r => r.Status == ExerciseStatus.Done), r => Assert.NotNull(r.CompletedAt));
        Assert.All(rows.Where(r => r.Status == ExerciseStatus.Pending), r => Assert.Null(r.CompletedAt));
    }

    [Fact]
    public async Task Sin_conexion_el_estado_viaja_en_el_envio_y_reenviar_no_duplica()
    {
        using var db = new TestDb();
        var bench = Exercise(db, "Banca");
        var row = Exercise(db, "Remo");
        OfflineSessionDto Bundle(ExerciseStatus? status) => new()
        {
            Date = TestDb.Clock.Today,
            StartedAt = DateTime.UtcNow.AddMinutes(-40),
            FinishedAt = DateTime.UtcNow.AddMinutes(-1),
            Exercises =
            [
                new() { ExerciseId = bench, Status = status, CompletedAt = DateTime.UtcNow.AddMinutes(-20), Sets = [new() { Weight = 60, Reps = 8 }] },
                new() { ExerciseId = row, Status = ExerciseStatus.Skipped, Sets = [] }
            ]
        };

        const string id = "aaaaaaaa-1111-4222-8333-bbbbbbbbbbbb";
        var first = (WorkoutSessionDto)Assert.IsType<OkObjectResult>((await Api(db).SyncOffline(id, Bundle(ExerciseStatus.Done))).Result).Value!;
        var again = (WorkoutSessionDto)Assert.IsType<OkObjectResult>((await Api(db).SyncOffline(id, Bundle(ExerciseStatus.Done))).Result).Value!;

        Assert.Equal(first.Id, again.Id);
        Assert.Equal([ExerciseStatus.Done, ExerciseStatus.Skipped], first.Exercises.OrderBy(e => e.Order).Select(e => e.Status));
        Assert.NotNull(first.Exercises.First(e => e.ExerciseId == bench).CompletedAt);
        using var c = db.Context();
        Assert.Equal(2, await c.SessionExercises.CountAsync());
    }

    [Fact]
    public async Task Un_envio_sin_estado_no_toca_el_que_ya_tenia_el_ejercicio()
    {
        using var db = new TestDb();
        var (session, items) = await Started(db);
        await Set(db, session, items[2], ExerciseStatus.Done);

        var bench = (await Api(db).GetById(session)).Value ?? ((WorkoutSessionDto)Assert.IsType<OkObjectResult>((await Api(db).GetById(session)).Result).Value!);
        var dto = new OfflineSessionDto
        {
            SessionId = session,
            Date = TestDb.Clock.Today,
            Exercises = bench.Exercises.Select(e => new OfflineExerciseDto { ExerciseId = e.ExerciseId, Sets = e.Sets.Select(s => new OfflineSetDto { Weight = s.Weight, Reps = s.Reps }).ToList() }).ToList()
        };
        var sent = (WorkoutSessionDto)Assert.IsType<OkObjectResult>((await Api(db).SyncOffline("0f1c3a52-7d4e-4b59-9a31-5a2f0c1d8e77", dto)).Result).Value!;

        Assert.Equal(ExerciseStatus.Done, sent.Exercises.First(e => e.Id == items[2]).Status);
    }
}
