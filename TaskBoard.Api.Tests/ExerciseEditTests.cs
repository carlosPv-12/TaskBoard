using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Tests;

/// <summary>«Cambiar por otro» desde el entreno (también sin conexión) y el descanso por defecto.</summary>
public class ExerciseEditTests
{
    private const string Client = "0f1c3a52-7d4e-4b59-9a31-5a2f0c1d8e77";

    private static WorkoutSessionsController Api(TestDb db, int user = TestDb.Me) =>
        db.Controller(c => new WorkoutSessionsController(c, TestDb.Clock), user);

    private static int Exercise(TestDb db, string name, ExerciseType type = ExerciseType.Strength, int user = TestDb.Me)
    {
        using var c = db.Context();
        var e = new Exercise { Name = name, MuscleGroup = "Pecho", UserId = user, Type = type };
        c.Exercises.Add(e);
        c.SaveChanges();
        return e.Id;
    }

    private static T Ok<T>(ActionResult<T> result) => (T)Assert.IsType<OkObjectResult>(result.Result).Value!;

    /// <summary>Un entreno en curso desde una rutina con objetivo (3 series, 90 s de descanso) en el primer ejercicio.</summary>
    private static async Task<(WorkoutSessionDto Session, int Bench, int Row)> FromRoutine(TestDb db)
    {
        var bench = Exercise(db, "Press banca");
        var row = Exercise(db, "Remo");
        int routineId;
        using (var c = db.Context())
        {
            var routine = new Routine { UserId = TestDb.Me, Name = "Empuje" };
            routine.RoutineExercises.Add(new RoutineExercise { ExerciseId = bench, Order = 0, TargetSets = 3, TargetRepsMin = 8, TargetRepsMax = 8, RestSeconds = 90 });
            routine.RoutineExercises.Add(new RoutineExercise { ExerciseId = row, Order = 1, TargetSets = 3 });
            c.Routines.Add(routine);
            c.SaveChanges();
            routineId = routine.Id;
        }
        var started = (WorkoutSessionDto)Assert.IsType<CreatedAtActionResult>((await Api(db).Start(new StartSessionDto { RoutineIds = [routineId] })).Result).Value!;
        return (started, bench, row);
    }

    [Fact]
    public async Task Cambiar_por_otro_conserva_el_hueco_el_descanso_y_el_objetivo()
    {
        using var db = new TestDb();
        var (session, bench, _) = await FromRoutine(db);
        var machine = Exercise(db, "Press en máquina");
        var first = session.Exercises.First(e => e.ExerciseId == bench);

        var result = Ok(await Api(db).ReplaceExercise(session.Id, first.Id, new ReplaceSessionExerciseDto { ExerciseId = machine }));

        Assert.Equal(("Press en máquina", first.Id, 0, 90, 3), (result.ExerciseName, result.Id, result.Order, result.RestSeconds, result.TargetSets));
        var again = Ok(await Api(db).GetById(session.Id));
        Assert.Equal(["Press en máquina", "Remo"], again.Exercises.OrderBy(e => e.Order).Select(e => e.ExerciseName));
    }

    [Fact]
    public async Task Cambiar_a_otro_tipo_borra_el_objetivo_que_ya_no_vale()
    {
        using var db = new TestDb();
        var (session, bench, _) = await FromRoutine(db);
        var plank = Exercise(db, "Plancha", ExerciseType.Time);
        var first = session.Exercises.First(e => e.ExerciseId == bench);

        var result = Ok(await Api(db).ReplaceExercise(session.Id, first.Id, new ReplaceSessionExerciseDto { ExerciseId = plank }));

        Assert.Equal((null, null, 90), (result.TargetSets, result.TargetRepsMax, result.RestSeconds));
    }

    [Fact]
    public async Task No_se_cambia_un_ejercicio_con_series_ni_en_un_entreno_terminado_ni_por_uno_ajeno()
    {
        using var db = new TestDb();
        var (session, bench, row) = await FromRoutine(db);
        var machine = Exercise(db, "Press en máquina");
        var foreign = Exercise(db, "De otro", user: TestDb.Other);
        var first = session.Exercises.First(e => e.ExerciseId == bench);
        var second = session.Exercises.First(e => e.ExerciseId == row);
        await Api(db).AddSet(session.Id, first.Id, new CreateWorkoutSetDto { Weight = 60, Reps = 8 });

        Assert.IsType<ConflictObjectResult>((await Api(db).ReplaceExercise(session.Id, first.Id, new() { ExerciseId = machine })).Result);
        Assert.IsType<BadRequestObjectResult>((await Api(db).ReplaceExercise(session.Id, second.Id, new() { ExerciseId = foreign })).Result);
        Assert.IsType<NotFoundResult>((await Api(db, TestDb.Other).ReplaceExercise(session.Id, second.Id, new() { ExerciseId = machine })).Result);

        await Api(db).Finish(session.Id, new FinishSessionDto());
        Assert.IsType<ConflictObjectResult>((await Api(db).ReplaceExercise(session.Id, second.Id, new() { ExerciseId = machine })).Result);
    }

    [Fact]
    public async Task Sin_conexion_el_cambio_viaja_en_el_envio_y_ocupa_el_hueco_sin_dejar_el_antiguo()
    {
        using var db = new TestDb();
        var (_, bench, row) = await FromRoutine(db);
        using (var c = db.Context()) // el móvil empezó la rutina sin conexión: el servidor la crea al recibirla
        {
            await c.WorkoutSessions.Where(s => s.UserId == TestDb.Me).ExecuteDeleteAsync();
        }
        var routineId = (await db.Context().Routines.FirstAsync()).Id;
        var machine = Exercise(db, "Press en máquina");

        OfflineSessionDto Bundle() => new()
        {
            Date = TestDb.Clock.Today,
            RoutineIds = [routineId],
            StartedAt = DateTime.UtcNow.AddMinutes(-30),
            FinishedAt = DateTime.UtcNow.AddMinutes(-1),
            Exercises =
            [
                new() { ExerciseId = machine, ReplacesExerciseId = bench, Sets = [new() { Weight = 50, Reps = 10 }] },
                new() { ExerciseId = row, Sets = [new() { Weight = 40, Reps = 10 }] }
            ]
        };

        var first = Ok(await Api(db).SyncOffline(Client, Bundle()));
        var again = Ok(await Api(db).SyncOffline(Client, Bundle()));

        Assert.Equal(first.Id, again.Id);
        var exercises = first.Exercises.OrderBy(e => e.Order).ToList();
        Assert.Equal(["Press en máquina", "Remo"], exercises.Select(e => e.ExerciseName));
        Assert.Equal((90, 3), (exercises[0].RestSeconds, exercises[0].TargetSets)); // conserva lo de la rutina
        using var check = db.Context();
        Assert.Equal(2, await check.SessionExercises.CountAsync());
    }

    [Fact]
    public async Task Lo_que_se_quita_en_el_movil_de_un_entreno_ya_en_el_servidor_se_quita_tambien_alli()
    {
        using var db = new TestDb();
        var (session, bench, row) = await FromRoutine(db);
        var machine = Exercise(db, "Press en máquina");

        var sent = Ok(await Api(db).SyncOffline(Client, new OfflineSessionDto
        {
            SessionId = session.Id,
            Date = session.Date,
            Exercises = [new() { ExerciseId = machine, ReplacesExerciseId = bench, Sets = [] }] // quitó el remo
        }));

        Assert.Equal(["Press en máquina"], sent.Exercises.Select(e => e.ExerciseName));
    }

    [Fact]
    public async Task El_descanso_por_defecto_son_120_y_75_y_lo_que_se_guarda_se_devuelve()
    {
        using var db = new TestDb();
        GymSettingsController Settings() => db.Controller(c => new GymSettingsController(c));

        var initial = Ok(await Settings().Get());
        Assert.Equal((120, 75), (initial.RestBasicSeconds, initial.RestOtherSeconds));

        var saved = Ok(await Settings().Save(new GymSettingsDto { RestBasicSeconds = 180, RestOtherSeconds = 60 }));
        Assert.Equal((180, 60), (saved.RestBasicSeconds, saved.RestOtherSeconds));
        Assert.Equal((180, 60), (Ok(await Settings().Get()).RestBasicSeconds, Ok(await Settings().Get()).RestOtherSeconds));

        // Volver a los valores de fábrica no guarda nada: seguirá los futuros cambios
        await Settings().Save(new GymSettingsDto());
        using var c = db.Context();
        var profile = await c.UserProfiles.SingleAsync();
        Assert.Equal((null, null), (profile.RestBasicSeconds, profile.RestOtherSeconds));
    }
}
