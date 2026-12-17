using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class ExerciseCatalogTests : IDisposable
{
    private readonly TestDb _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task Overview_gives_the_best_set_of_the_last_finished_session_and_active_routines()
    {
        using (var context = _db.Context())
        {
            var press = new Exercise { Id = 1, Name = "Press banca", MuscleGroup = "Pecho", UserId = TestDb.Me };
            var unused = new Exercise { Id = 2, Name = "Remo", MuscleGroup = "Espalda", UserId = TestDb.Me };
            context.Exercises.AddRange(press, unused);
            context.Routines.AddRange(
                new Routine { UserId = TestDb.Me, Name = "Empuje", RoutineExercises = [new() { ExerciseId = 1 }] },
                new Routine { UserId = TestDb.Me, Name = "Vieja", IsArchived = true, RoutineExercises = [new() { ExerciseId = 1 }] });

            WorkoutSession Session(int day, SessionStatus status, params (decimal Weight, int Reps)[] sets) => new()
            {
                UserId = TestDb.Me,
                Date = new DateOnly(2026, 12, day),
                Status = status,
                SessionExercises =
                [
                    new() { ExerciseId = 1, Sets = sets.Select((s, i) => new WorkoutSet { SetNumber = i + 1, Weight = s.Weight, Reps = s.Reps }).ToList() }
                ]
            };

            context.WorkoutSessions.AddRange(
                Session(1, SessionStatus.Finished, (100m, 1)),
                Session(10, SessionStatus.Finished, (60m, 8), (70m, 5), (70m, 6)),
                Session(15, SessionStatus.InProgress, (200m, 1)));
            await context.SaveChangesAsync();
        }

        var overview = await ExerciseCatalogService.OverviewAsync(_db.Context(), TestDb.Me);

        var press1 = overview.Single(o => o.ExerciseId == 1);
        Assert.Equal(["Empuje"], press1.Routines);
        Assert.Equal((new DateOnly(2026, 12, 10), 70m, 6), (press1.LastDate!.Value, press1.LastWeight!.Value, press1.LastReps!.Value));
        Assert.Null(overview.Single(o => o.ExerciseId == 2).LastDate);
        Assert.Empty(await ExerciseCatalogService.OverviewAsync(_db.Context(), TestDb.Other));
    }
}
