using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Extensions;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ExercisesController : ControllerBase
{
    private readonly AppDbContext _context;

    public ExercisesController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<ExerciseDto>>> GetAll()
    {
        var userId = User.GetUserId();

        var exercises = await _context.Exercises
            .Where(e => e.UserId == userId)
            .OrderBy(e => e.Name)
            .ToListAsync();

        return Ok(exercises.Select(MapToDto));
    }

    [HttpGet("overview")]
    public async Task<ActionResult<IEnumerable<ExerciseOverviewDto>>> Overview() =>
        Ok(await ExerciseCatalogService.OverviewAsync(_context, User.GetUserId()));

    [HttpGet("{id}")]
    public async Task<ActionResult<ExerciseDto>> GetById(int id)
    {
        var exercise = await FindOwnedAsync(id);
        return exercise is null ? NotFound() : Ok(MapToDto(exercise));
    }

    [HttpPost]
    public async Task<ActionResult<ExerciseDto>> Create(CreateExerciseDto dto)
    {
        var exercise = new Exercise
        {
            Name = dto.Name,
            MuscleGroup = dto.MuscleGroup,
            Type = dto.Type,
            UserId = User.GetUserId()
        };

        ApplyLoad(exercise, dto.LoadMode, dto.BodyweightFactor, dto.IsUnilateral, dto.SecondaryMuscleGroups);

        _context.Exercises.Add(exercise);
        await _context.SaveChangesAsync();

        return CreatedAtAction(nameof(GetById), new { id = exercise.Id }, MapToDto(exercise));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, UpdateExerciseDto dto)
    {
        var exercise = await FindOwnedAsync(id);

        if (exercise is null)
        {
            return NotFound();
        }

        // Cambiar fuerza <-> tiempo con series ya registradas dejaría datos incoherentes (y la gráfica rota)
        if (exercise.Type != dto.Type &&
            await _context.WorkoutSets.AnyAsync(s => s.SessionExercise!.ExerciseId == id))
        {
            return Conflict(new { error = "No se puede cambiar el tipo: el ejercicio ya tiene series registradas." });
        }

        exercise.Name = dto.Name;
        exercise.MuscleGroup = dto.MuscleGroup;
        exercise.Type = dto.Type;
        ApplyLoad(exercise, dto.LoadMode, dto.BodyweightFactor, dto.IsUnilateral, dto.SecondaryMuscleGroups);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var exercise = await FindOwnedAsync(id);

        if (exercise is null)
        {
            return NotFound();
        }

        var isUsedInRoutines = await _context.RoutineExercises.AnyAsync(re => re.ExerciseId == id);
        var isUsedInSessions = await _context.SessionExercises.AnyAsync(se => se.ExerciseId == id);

        if (isUsedInRoutines || isUsedInSessions)
        {
            return Conflict(new { error = "No se puede eliminar: el ejercicio ya se usa en una rutina o en un entreno registrado." });
        }

        _context.Exercises.Remove(exercise);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>
    /// Clasifica de una vez los ejercicios que aún no se han revisado.
    /// Con dryRun=true (por defecto) solo devuelve los cambios, sin guardarlos.
    /// </summary>
    [HttpPost("auto-classify")]
    public async Task<ActionResult<IEnumerable<ExerciseClassificationDto>>> AutoClassify([FromQuery] bool dryRun = true)
    {
        var userId = User.GetUserId();
        var candidates = await _context.Exercises
            .Where(e => e.UserId == userId && !e.LoadConfigured && e.LoadMode == LoadMode.External)
            .OrderBy(e => e.Name)
            .ToListAsync();

        var changes = new List<ExerciseClassificationDto>();

        foreach (var exercise in candidates)
        {
            var proposal = ExerciseClassifier.Classify(exercise.Name, exercise.MuscleGroup, exercise.Type);
            if (proposal is null) continue;

            changes.Add(new ExerciseClassificationDto
            {
                ExerciseId = exercise.Id,
                Name = exercise.Name,
                LoadMode = proposal.LoadMode,
                BodyweightFactor = proposal.BodyweightFactor,
                IsUnilateral = proposal.IsUnilateral,
                SecondaryMuscleGroups = proposal.SecondaryMuscleGroups
            });

            if (!dryRun)
            {
                exercise.LoadMode = proposal.LoadMode;
                exercise.BodyweightFactor = proposal.BodyweightFactor;
                exercise.IsUnilateral = proposal.IsUnilateral;
                exercise.SecondaryMuscleGroups = JoinMuscles(proposal.SecondaryMuscleGroups);
                exercise.LoadConfigured = true;
            }
        }

        if (!dryRun)
        {
            await _context.SaveChangesAsync();
        }

        return Ok(changes);
    }

    private static void ApplyLoad(
        Exercise exercise, LoadMode? loadMode, decimal? factor, bool? isUnilateral, List<string>? secondary)
    {
        var before = (exercise.LoadMode, exercise.BodyweightFactor, exercise.IsUnilateral, exercise.SecondaryMuscleGroups);

        exercise.LoadMode = loadMode ?? exercise.LoadMode;
        exercise.IsUnilateral = isUnilateral ?? exercise.IsUnilateral;

        // El factor solo tiene sentido con peso corporal
        exercise.BodyweightFactor = exercise.LoadMode == LoadMode.Bodyweight
            ? factor ?? exercise.BodyweightFactor ?? 1m
            : null;

        if (secondary is not null)
        {
            exercise.SecondaryMuscleGroups = JoinMuscles(secondary);
        }

        // Solo cuenta como revisado si de verdad se ha tocado la carga (no al cambiar el nombre)
        if (before != (exercise.LoadMode, exercise.BodyweightFactor, exercise.IsUnilateral, exercise.SecondaryMuscleGroups))
        {
            exercise.LoadConfigured = true;
        }
    }

    private static string JoinMuscles(IEnumerable<string> muscles) =>
        string.Join(",", muscles
            .Select(m => m.Replace(",", "").Trim())
            .Where(m => m.Length is > 0 and <= 30)
            .Distinct()
            .Take(6));

    private static List<string> SplitMuscles(string muscles) =>
        muscles.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();

    // Equivalente a findByIdAndUserId(id, userId) de Spring Data:
    // si no existe o no es tuyo, el resultado es el mismo (null → 404).
    private Task<Exercise?> FindOwnedAsync(int id)
    {
        var userId = User.GetUserId();
        return _context.Exercises.FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId);
    }

    private static ExerciseDto MapToDto(Exercise exercise) => new()
    {
        Id = exercise.Id,
        Name = exercise.Name,
        MuscleGroup = exercise.MuscleGroup,
        Type = exercise.Type,
        LoadMode = exercise.LoadMode,
        BodyweightFactor = exercise.BodyweightFactor,
        IsUnilateral = exercise.IsUnilateral,
        SecondaryMuscleGroups = SplitMuscles(exercise.SecondaryMuscleGroups)
    };

}