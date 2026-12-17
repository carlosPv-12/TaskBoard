using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Tests;

public class RoutinesTests
{
    private static int SeedExercise(TestDb db)
    {
        using var c = db.Context();
        var e = new Exercise { Name = "Press banca", MuscleGroup = "Pecho", UserId = TestDb.Me };
        c.Exercises.Add(e);
        c.SaveChanges();
        return e.Id;
    }

    [Fact]
    public async Task Los_objetivos_se_guardan_y_un_cliente_antiguo_no_los_borra()
    {
        using var db = new TestDb();
        var ex = SeedExercise(db);
        var api = db.Controller(c => new RoutinesController(c));

        var created = await api.Create(new CreateRoutineDto
        {
            Name = "Torso fuerza",
            ExerciseIds = [ex],
            DayOfWeek = 1,
            Targets = [new RoutineExerciseTargetDto { TargetSets = 4, TargetRepsMin = 4, TargetRepsMax = 6, TargetRir = 2, RestSeconds = 180 }]
        });
        var routine = (RoutineDto)((CreatedAtActionResult)created.Result!).Value!;

        // Sin "Targets", como haría la app antigua
        await db.Controller(c => new RoutinesController(c))
            .Update(routine.Id, new UpdateRoutineDto { Name = "Torso fuerza 2", ExerciseIds = [ex], DayOfWeek = 1 });

        using var context = db.Context();
        var item = context.RoutineExercises.Single();
        Assert.Equal((4, 4, 6, 2, 180), (item.TargetSets, item.TargetRepsMin, item.TargetRepsMax, item.TargetRir, item.RestSeconds));
    }

    [Fact]
    public async Task El_objetivo_en_segundos_pasa_de_la_rutina_al_entreno()
    {
        using var db = new TestDb();
        int plank;
        using (var c = db.Context())
        {
            var e = new Exercise { Name = "Plancha", MuscleGroup = "Core", Type = ExerciseType.Time, UserId = TestDb.Me };
            c.Exercises.Add(e);
            c.SaveChanges();
            plank = e.Id;
        }

        var created = await db.Controller(c => new RoutinesController(c)).Create(new CreateRoutineDto
        {
            Name = "Core",
            ExerciseIds = [plank],
            Targets = [new RoutineExerciseTargetDto { TargetSets = 3, TargetSeconds = 45, RestSeconds = 30 }]
        });
        var routine = (RoutineDto)((CreatedAtActionResult)created.Result!).Value!;
        Assert.Equal(45, routine.Exercises.Single().TargetSeconds);

        var started = await db.Controller(c => new WorkoutSessionsController(c, TestDb.Clock))
            .Start(new StartSessionDto { RoutineIds = [routine.Id] });
        var session = (WorkoutSessionDto)((CreatedAtActionResult)started.Result!).Value!;
        Assert.Equal(45, session.Exercises.Single().TargetSeconds);

        // Un objetivo imposible (menos de 5 s) lo rechaza la validación del DTO
        Assert.Contains(typeof(RoutineExerciseTargetDto).GetProperty(nameof(RoutineExerciseTargetDto.TargetSeconds))!.GetCustomAttributes(false),
            a => a is System.ComponentModel.DataAnnotations.RangeAttribute r && (int)r.Minimum == 5);
    }

    [Fact]
    public async Task Rango_de_repeticiones_incoherente_se_rechaza()
    {
        using var db = new TestDb();
        var ex = SeedExercise(db);
        var result = await db.Controller(c => new RoutinesController(c)).Create(new CreateRoutineDto
        {
            Name = "Mala",
            ExerciseIds = [ex],
            Targets = [new RoutineExerciseTargetDto { TargetRepsMin = 8, TargetRepsMax = 5 }]
        });

        Assert.IsType<BadRequestObjectResult>(result.Result);
    }

    [Fact]
    public async Task Solo_el_dueno_puede_archivar()
    {
        using var db = new TestDb();
        var ex = SeedExercise(db);
        var created = await db.Controller(c => new RoutinesController(c))
            .Create(new CreateRoutineDto { Name = "Vieja", ExerciseIds = [ex] });
        var id = ((RoutineDto)((CreatedAtActionResult)created.Result!).Value!).Id;

        var other = await db.Controller(c => new RoutinesController(c), TestDb.Other)
            .Archive(id, new ArchiveRoutineDto { Archived = true });
        Assert.IsType<NotFoundResult>(other.Result);

        var mine = await db.Controller(c => new RoutinesController(c)).Archive(id, new ArchiveRoutineDto { Archived = true });
        Assert.True(((RoutineDto)((OkObjectResult)mine.Result!).Value!).IsArchived);
    }
}
