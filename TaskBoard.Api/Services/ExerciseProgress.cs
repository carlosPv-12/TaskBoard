using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Estado de cada ejercicio de un entreno: hecho, a medias (empezado sin terminar), saltado o sin tocar.</summary>
public static class ExerciseProgress
{
    public const string Done = "hecho";
    public const string Partial = "a medias";
    public const string Skipped = "saltado";
    public const string Untouched = "pendiente";

    public static string Label(SessionExercise e) => e.Status switch
    {
        ExerciseStatus.Done => Done,
        ExerciseStatus.Skipped => Skipped,
        _ => e.Sets.Count > 0 ? Partial : Untouched
    };

    public static ExerciseCountsDto Count(IEnumerable<SessionExercise> exercises)
    {
        var ordered = exercises.OrderBy(e => e.Order).ToList();
        string Name(SessionExercise e) => e.Exercise?.Name ?? string.Empty;
        return new ExerciseCountsDto
        {
            Done = ordered.Count(e => Label(e) == Done),
            Partial = ordered.Count(e => Label(e) == Partial),
            Skipped = ordered.Count(e => Label(e) == Skipped),
            Untouched = ordered.Count(e => Label(e) == Untouched),
            PartialNames = ordered.Where(e => Label(e) == Partial).Select(Name).ToList(),
            SkippedNames = ordered.Where(e => Label(e) == Skipped).Select(Name).ToList()
        };
    }
}
