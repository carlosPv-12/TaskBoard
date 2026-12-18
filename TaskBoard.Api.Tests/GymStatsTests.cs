using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class GymStatsTests
{
    [Theory]
    [InlineData(100, 1, 100)]    // una repetición: es el propio peso
    [InlineData(100, 10, 133.33)] // 100 × (1 + 10/30)
    [InlineData(80, 5, 93.33)]
    public void Epley(double load, int reps, double expected) =>
        Assert.Equal((decimal)expected, GymMath.Epley((decimal)load, reps)!.Value, 2);

    [Theory]
    [InlineData(13)] // más de 12 repeticiones no es fiable
    [InlineData(0)]
    public void Epley_no_se_fia_de_series_largas(int reps) =>
        Assert.Null(GymMath.Epley(100, reps));

    [Fact]
    public void Epley_sin_carga_no_calcula() => Assert.Null(GymMath.Epley(null, 5));

    [Fact]
    public void La_semana_empieza_el_lunes()
    {
        Assert.Equal(new DateOnly(2026, 12, 14), GymMath.WeekStart(new DateOnly(2026, 12, 20))); // domingo
        Assert.Equal(new DateOnly(2026, 12, 14), GymMath.WeekStart(new DateOnly(2026, 12, 14)));
    }

    private static IEnumerable<DateOnly> Days(DateOnly weekStart, int count) =>
        Enumerable.Range(0, count).Select(i => weekStart.AddDays(i));

    [Fact]
    public void Dos_entrenos_el_mismo_dia_cuentan_como_un_dia()
    {
        var thisWeek = new DateOnly(2026, 12, 14);
        var dates = Days(thisWeek.AddDays(-7), 4).Concat(Days(thisWeek.AddDays(-7), 4)); // 8 entrenos en 4 días

        Assert.Equal(0, GymStatsService.Streak(dates, thisWeek));
    }

    [Fact]
    public async Task La_racha_es_la_del_habito_del_gimnasio_con_su_objetivo_y_sus_dias()
    {
        using var db = new TestDb();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monday = HabitProgress.StartOfWeek(today);

        using (var c = db.Context())
        {
            // Hábito de 3 a la semana, creado hace 5 semanas; cumplido las 2 semanas anteriores
            var habit = new Habit { UserId = TestDb.Me, Name = "Gimnasio", TimesPerWeek = 3, CreatedAt = DateTime.UtcNow.AddDays(-35) };
            foreach (var week in new[] { -7, -14 })
                for (var d = 0; d < 3; d++)
                    habit.Logs.Add(new HabitLog { Date = monday.AddDays(week + d), Completed = true });
            c.Habits.Add(habit);
            c.SaveChanges();
        }

        var overview = await GymStatsService.OverviewAsync(db.Context(), TestDb.Me, 1, today);
        Assert.Equal((3, 2, "weeks"), (overview.WeeklyTarget, overview.StreakWeeks, overview.StreakUnit));

        // Sin hábito (otra cuenta) se usan los entrenos con el objetivo por defecto
        var other = await GymStatsService.OverviewAsync(db.Context(), TestDb.Other, 1, today);
        Assert.Equal((GymStatsService.WeeklyTarget, 0), (other.WeeklyTarget, other.StreakWeeks));
    }

    [Fact]
    public void Racha_de_semanas_cumpliendo()
    {
        var thisWeek = new DateOnly(2026, 12, 14);
        var dates = Days(thisWeek.AddDays(-7), 5).Concat(Days(thisWeek.AddDays(-14), 5)).Concat(Days(thisWeek.AddDays(-28), 5));

        // La semana actual (sin entrenos aún) no rompe la racha: 2 semanas
        Assert.Equal(2, GymStatsService.Streak(dates, thisWeek));
        // Si la actual ya llega, suma
        Assert.Equal(3, GymStatsService.Streak(dates.Concat(Days(thisWeek, 5)), thisWeek));
        Assert.Equal(0, GymStatsService.Streak([], thisWeek));
    }

    [Fact]
    public void Series_por_musculo_con_principal_y_secundario_y_alertas()
    {
        var thisWeek = new DateOnly(2026, 12, 14);
        var lastWeek = thisWeek.AddDays(-7);

        var stats = GymStatsService.BuildMuscles(
        [
            (lastWeek, "Pecho", "Tríceps,Hombros", 12),
            (lastWeek.AddDays(2), "Hombros", "Tríceps", 6),
            (lastWeek, "Espalda", "Bíceps", 22),
            (thisWeek, "Pecho", "Tríceps", 3)
        ], thisWeek.AddDays(-14), thisWeek);

        var chest = stats.Muscles.Single(m => m.Muscle == "Pecho");
        Assert.Equal(12m, chest.LastWeekSets);
        Assert.Equal("ok", chest.Status);

        // Tríceps: 12 × 0,5 + 6 × 0,5 = 9 → por debajo de 10
        var triceps = stats.Muscles.Single(m => m.Muscle == "Tríceps");
        Assert.Equal(9m, triceps.LastWeekSets);
        Assert.Equal("low", triceps.Status);

        Assert.Equal("high", stats.Muscles.Single(m => m.Muscle == "Espalda").Status);
        Assert.Contains(stats.Split, s => s.Name == "Empuje");
    }

    [Fact]
    public async Task Fuerza_relativa_y_puntos_del_ejercicio_solo_con_datos_propios()
    {
        using var db = new TestDb();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        int benchId;

        using (var c = db.Context())
        {
            c.BodyMeasurements.Add(new BodyMeasurement { UserId = TestDb.Me, Date = today.AddDays(-30), WeightKg = 80 });
            var bench = new Exercise { Name = "Press banca", MuscleGroup = "Pecho", UserId = TestDb.Me };
            c.Exercises.Add(bench);
            var session = new WorkoutSession { UserId = TestDb.Me, Date = today.AddDays(-2), Status = SessionStatus.Finished };
            session.SessionExercises.Add(new SessionExercise
            {
                Exercise = bench,
                Sets = { new WorkoutSet { SetNumber = 1, Weight = 80, Reps = 5 }, new WorkoutSet { SetNumber = 2, Weight = 100, Reps = 1 } }
            });
            c.WorkoutSessions.Add(session);
            c.SaveChanges();
            benchId = bench.Id;
        }

        var api = db.Controller(c => new GymStatsController(c, TestDb.Clock));

        var body = (BodyStatsDto)((OkObjectResult)(await api.Body()).Result!).Value!;
        var lift = body.Lifts.Single(l => l.Lift == "Press banca");
        Assert.Equal(1.25m, lift.Ratio); // 100 kg ÷ 80 kg
        Assert.Equal("Intermedio", lift.Level);
        Assert.Null(body.Lifts.Single(l => l.Lift == "Sentadilla").Ratio);

        var stats = (ExerciseStatsDto)((OkObjectResult)(await api.Exercise(benchId)).Result!).Value!;
        Assert.Equal(100m, stats.Points.Single().BestLoadKg);
        Assert.Contains(stats.Records, r => r.Reps == 5 && r.LoadKg == 80);
        Assert.Contains(stats.Records, r => r.Reps == 1 && r.LoadKg == 100);

        // Otro usuario no ve el ejercicio
        var other = db.Controller(c => new GymStatsController(c, TestDb.Clock), TestDb.Other);
        Assert.IsType<NotFoundResult>((await other.Exercise(benchId)).Result);
    }
}
