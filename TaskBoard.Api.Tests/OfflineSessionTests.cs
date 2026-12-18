using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

/// <summary>Entrenos apuntados sin conexión: se envían enteros y reenviarlos no duplica nada.</summary>
public class OfflineSessionTests
{
    private const string ClientId = "0f1c3a52-7d4e-4b59-9a31-5a2f0c1d8e77";

    private static WorkoutSessionsController Api(TestDb db, int user = TestDb.Me) =>
        db.Controller(c => new WorkoutSessionsController(c, TestDb.Clock), user);

    private static (int Bench, int Row, int Plank) Catalog(TestDb db)
    {
        using var c = db.Context();
        var bench = new Exercise { Name = "Press banca", MuscleGroup = "Pecho", UserId = TestDb.Me };
        var row = new Exercise { Name = "Remo", MuscleGroup = "Espalda", UserId = TestDb.Me };
        var plank = new Exercise { Name = "Plancha", MuscleGroup = "Core", UserId = TestDb.Me, Type = ExerciseType.Time };
        c.Exercises.AddRange(bench, row, plank);
        c.SaveChanges();
        return (bench.Id, row.Id, plank.Id);
    }

    private static OfflineSessionDto Workout(int bench, int plank, bool finished = true) => new()
    {
        Date = TestDb.Clock.Today,
        StartedAt = DateTime.UtcNow.AddMinutes(-50),
        FinishedAt = finished ? DateTime.UtcNow.AddMinutes(-2) : null,
        SessionRpe = 7,
        Notes = "sin cobertura",
        Exercises =
        [
            new() { ExerciseId = bench, Sets = [new() { Weight = 60, Reps = 8 }, new() { Weight = 62.5m, Reps = 6 }] },
            new() { ExerciseId = plank, Sets = [new() { DurationSeconds = 45 }] }
        ]
    };

    private static WorkoutSessionDto Body(ActionResult<WorkoutSessionDto> result) =>
        (WorkoutSessionDto)Assert.IsType<OkObjectResult>(result.Result).Value!;

    [Fact]
    public async Task Un_entreno_hecho_entero_sin_conexion_se_crea_terminado_y_reenviarlo_no_lo_duplica()
    {
        using var db = new TestDb();
        var (bench, _, plank) = Catalog(db);

        var first = Body(await Api(db).SyncOffline(ClientId, Workout(bench, plank)));
        var again = Body(await Api(db).SyncOffline(ClientId, Workout(bench, plank)));

        Assert.Equal(first.Id, again.Id);
        Assert.Equal(SessionStatus.Finished, first.Status);
        Assert.Equal((7, "sin cobertura"), (first.SessionRpe, first.Notes));
        Assert.InRange(first.DurationMinutes!.Value, 47, 49);
        Assert.Equal([2, 1], first.Exercises.Select(e => e.Sets.Count));
        Assert.Equal([1, 2], first.Exercises[0].Sets.Select(s => s.SetNumber));

        using var c = db.Context();
        Assert.Equal(1, c.WorkoutSessions.Count());
        Assert.Equal(3, c.WorkoutSets.Count());
    }

    [Fact]
    public async Task Al_terminar_marca_el_habito_del_gimnasio_una_sola_vez()
    {
        using var db = new TestDb();
        var (bench, _, plank) = Catalog(db);
        using (var c = db.Context())
        {
            c.Habits.Add(new Habit { UserId = TestDb.Me, Name = "Gimnasio" });
            c.SaveChanges();
        }

        await Api(db).SyncOffline(ClientId, Workout(bench, plank));
        await Api(db).SyncOffline(ClientId, Workout(bench, plank));

        using var check = db.Context();
        Assert.Equal(1, check.HabitLogs.Count(l => l.Completed));
    }

    [Fact]
    public async Task Un_entreno_empezado_con_conexion_adopta_las_series_apuntadas_despues_sin_duplicar()
    {
        using var db = new TestDb();
        var (bench, row, _) = Catalog(db);
        int routineId;
        using (var c = db.Context())
        {
            var routine = new Routine { UserId = TestDb.Me, Name = "Empuje" };
            routine.RoutineExercises.Add(new RoutineExercise { ExerciseId = bench, Order = 0, TargetSets = 3 });
            c.Routines.Add(routine);
            c.SaveChanges();
            routineId = routine.Id;
        }

        var started = await Api(db).Start(new StartSessionDto { RoutineIds = [routineId] });
        var serverSession = (WorkoutSessionDto)((CreatedAtActionResult)started.Result!).Value!;

        // Una serie ya estaba en el servidor; la conexión se cortó y se apuntaron otras dos y un ejercicio extra
        await Api(db).AddSet(serverSession.Id, serverSession.Exercises[0].Id, new CreateWorkoutSetDto { Weight = 50, Reps = 10 });
        var bundle = new OfflineSessionDto
        {
            SessionId = serverSession.Id,
            Date = serverSession.Date,
            StartedAt = serverSession.StartedAt,
            RoutineIds = [routineId],
            Exercises =
            [
                new() { ExerciseId = bench, Sets = [new() { Weight = 50, Reps = 10 }, new() { Weight = 55, Reps = 8 }, new() { Weight = 55, Reps = 7 }] },
                new() { ExerciseId = row, Sets = [new() { Weight = 40, Reps = 12 }] }
            ]
        };

        var first = Body(await Api(db).SyncOffline(ClientId, bundle));
        var again = Body(await Api(db).SyncOffline(ClientId, bundle));

        Assert.Equal(serverSession.Id, first.Id);
        Assert.Equal(SessionStatus.InProgress, first.Status);
        Assert.Equal([3, 1], again.Exercises.Select(e => e.Sets.Count));
        Assert.Equal(3, again.Exercises[0].TargetSets); // conserva el objetivo de la rutina
        using var c2 = db.Context();
        Assert.Equal(1, c2.WorkoutSessions.Count());
        Assert.Equal(4, c2.WorkoutSets.Count());

        // Terminarlo sin conexión y enviarlo después
        bundle.FinishedAt = DateTime.UtcNow.AddMinutes(-1);
        Assert.Equal(SessionStatus.Finished, Body(await Api(db).SyncOffline(ClientId, bundle)).Status);
    }

    [Fact]
    public async Task Un_entreno_en_curso_no_se_crea_si_ya_hay_otro_pero_uno_terminado_si()
    {
        using var db = new TestDb();
        var (bench, _, plank) = Catalog(db);
        await Api(db).Start(new StartSessionDto());

        Assert.IsType<ConflictObjectResult>((await Api(db).SyncOffline(ClientId, Workout(bench, plank, finished: false))).Result);
        Assert.Equal(SessionStatus.Finished, Body(await Api(db).SyncOffline(ClientId, Workout(bench, plank))).Status);
    }

    [Fact]
    public async Task Valida_los_datos_y_solo_usa_ejercicios_propios()
    {
        using var db = new TestDb();
        var (bench, _, plank) = Catalog(db);

        var foreign = Workout(bench, plank);
        Assert.IsType<BadRequestObjectResult>((await Api(db, TestDb.Other).SyncOffline(ClientId, foreign)).Result);

        var broken = Workout(bench, plank);
        broken.Exercises[0].Sets[0].Reps = null; // una serie de fuerza sin repeticiones
        Assert.IsType<BadRequestObjectResult>((await Api(db).SyncOffline(ClientId, broken)).Result);

        var old = Workout(bench, plank);
        old.Date = TestDb.Clock.Today.AddDays(-60);
        Assert.IsType<BadRequestObjectResult>((await Api(db).SyncOffline(ClientId, old)).Result);
        Assert.IsType<BadRequestObjectResult>((await Api(db).SyncOffline("x", Workout(bench, plank))).Result);

        using var c = db.Context();
        Assert.Equal(0, c.WorkoutSessions.Count());
    }

    [Fact]
    public async Task Un_reloj_adelantado_no_pone_horas_en_el_futuro_y_otra_cuenta_no_ve_el_entreno()
    {
        using var db = new TestDb();
        var (bench, _, plank) = Catalog(db);
        var workout = Workout(bench, plank);
        workout.FinishedAt = DateTime.UtcNow.AddHours(3);
        workout.Exercises[0].Sets[0].CreatedAt = DateTime.UtcNow.AddHours(3);

        var saved = Body(await Api(db).SyncOffline(ClientId, workout));

        Assert.True(saved.FinishedAt <= DateTime.UtcNow.AddSeconds(5));
        Assert.True(saved.LastSetAt <= DateTime.UtcNow.AddSeconds(5));
        using var c = db.Context();
        Assert.Equal(0, c.WorkoutSessions.Count(s => s.UserId == TestDb.Other));
    }
}
