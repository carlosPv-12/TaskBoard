using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class SessionLifecycleTests
{
    private static WorkoutSessionsController Api(TestDb db, int user = TestDb.Me) =>
        db.Controller(c => new WorkoutSessionsController(c, TestDb.Clock), user);

    private static async Task<int> StartAsync(TestDb db, int user = TestDb.Me, params int[] routines)
    {
        var result = await Api(db, user).Start(new StartSessionDto { RoutineIds = routines.ToList() });
        return ((WorkoutSessionDto)((CreatedAtActionResult)result.Result!).Value!).Id;
    }

    [Fact]
    public async Task Solo_puede_haber_un_entreno_en_curso_por_usuario()
    {
        using var db = new TestDb();
        await StartAsync(db);

        var second = await Api(db).Start(new StartSessionDto());
        Assert.IsType<ConflictObjectResult>(second.Result);

        // Otro usuario no se ve afectado
        await StartAsync(db, TestDb.Other);
    }

    [Fact]
    public async Task Active_devuelve_el_entreno_o_204()
    {
        using var db = new TestDb();
        Assert.IsType<NoContentResult>((await Api(db).GetActive()).Result);

        var id = await StartAsync(db);
        var active = Assert.IsType<OkObjectResult>((await Api(db).GetActive()).Result);
        Assert.Equal(id, ((WorkoutSessionDto)active.Value!).Id);

        Assert.IsType<NoContentResult>((await Api(db, TestDb.Other).GetActive()).Result);
    }

    [Fact]
    public async Task Terminar_calcula_duracion_cambia_estado_y_no_se_puede_repetir()
    {
        using var db = new TestDb();
        var id = await StartAsync(db);
        using (var c = db.Context())
        {
            var s = c.WorkoutSessions.Single();
            s.StartedAt = DateTime.UtcNow.AddMinutes(-47);
            c.SaveChanges();
        }

        var result = await Api(db).Finish(id, new FinishSessionDto { SessionRpe = 8, Notes = " bien " });
        var summary = (SessionSummaryDto)((OkObjectResult)result.Result!).Value!;

        Assert.Equal(47, summary.DurationMinutes);
        Assert.Equal(8, summary.SessionRpe);
        using (var c = db.Context())
        {
            var s = c.WorkoutSessions.Single();
            Assert.Equal(SessionStatus.Finished, s.Status);
            Assert.Equal("bien", s.Notes);
        }

        Assert.IsType<ConflictObjectResult>((await Api(db).Finish(id, new FinishSessionDto())).Result);
        // Terminado: ya se puede empezar otro
        await StartAsync(db);
    }

    [Fact]
    public async Task No_se_puede_terminar_el_entreno_de_otro_ni_con_hora_imposible()
    {
        using var db = new TestDb();
        var id = await StartAsync(db);

        Assert.IsType<NotFoundResult>((await Api(db, TestDb.Other).Finish(id, new FinishSessionDto())).Result);
        Assert.IsType<BadRequestObjectResult>(
            (await Api(db).Finish(id, new FinishSessionDto { FinishedAt = DateTime.UtcNow.AddHours(-3) })).Result);
        Assert.IsType<NotFoundResult>((await Api(db, TestDb.Other).GetSummary(id)).Result);
    }

    [Fact]
    public async Task Al_terminar_se_marca_el_habito_gimnasio_salvo_que_se_desactive()
    {
        using var db = new TestDb();
        int habitId;
        using (var c = db.Context())
        {
            var habit = new Habit { UserId = TestDb.Me, Name = "gimnasio" };
            c.Habits.Add(habit);
            c.SaveChanges();
            habitId = habit.Id;
        }

        var id = await StartAsync(db);
        await Api(db).Finish(id, new FinishSessionDto());

        using (var c = db.Context())
        {
            Assert.True(c.HabitLogs.Single(l => l.HabitId == habitId).Completed);
        }

        // Con el ajuste "ninguno" no se toca nada
        await db.Controller(c => new GymSettingsController(c)).Save(new GymSettingsDto { GymHabitId = 0 });
        using (var c = db.Context())
        {
            c.HabitLogs.RemoveRange(c.HabitLogs);
            c.SaveChanges();
        }
        await Api(db).Finish(await StartAsync(db), new FinishSessionDto());
        using var after = db.Context();
        Assert.Empty(after.HabitLogs);
    }

    [Fact]
    public async Task El_resumen_detecta_records_solo_si_hay_historial()
    {
        using var db = new TestDb();
        int exerciseId;
        using (var c = db.Context())
        {
            var e = new Exercise { Name = "Press banca", MuscleGroup = "Pecho", UserId = TestDb.Me, SecondaryMuscleGroups = "Tríceps" };
            c.Exercises.Add(e);
            c.SaveChanges();
            exerciseId = e.Id;
        }

        async Task<SessionSummaryDto> Train(decimal weight, int reps)
        {
            var id = await StartAsync(db);
            var api = Api(db);
            var added = await api.AddExercise(id, new AddSessionExerciseDto { ExerciseId = exerciseId });
            var se = ((SessionExerciseDto)((OkObjectResult)added.Result!).Value!).Id;
            await api.AddSet(id, se, new CreateWorkoutSetDto { Weight = weight, Reps = reps });
            var finished = await Api(db).Finish(id, new FinishSessionDto());
            return (SessionSummaryDto)((OkObjectResult)finished.Result!).Value!;
        }

        var first = await Train(60, 8);
        Assert.Empty(first.Records);

        var second = await Train(65, 8);
        Assert.Contains(second.Records, r => r.Kind == "MaxLoad" && r.Value == 65 && r.Previous == 60);
        Assert.Contains(second.Records, r => r.Kind == "E1rm");
        Assert.Equal(520m, second.VolumeKg);
        Assert.Contains(second.Muscles, m => m.Muscle == "Tríceps" && m.Sets == 0.5m);
    }

    [Fact]
    public async Task Registrar_desde_el_calendario_queda_terminado_sin_hora_de_inicio()
    {
        using var db = new TestDb();
        await Api(db).Create(new CreateWorkoutSessionDto { Date = new DateOnly(2026, 5, 1), DurationMinutes = 60 });

        using var c = db.Context();
        var s = c.WorkoutSessions.Single();
        Assert.Equal(SessionStatus.Finished, s.Status);
        Assert.Null(s.StartedAt);
    }
}
