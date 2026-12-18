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
public class WorkoutSessionsController : ControllerBase
{
    private readonly AppDbContext _context;

    private readonly MadridClock _clock;

    public WorkoutSessionsController(AppDbContext context, MadridClock clock)
    {
        _clock = clock;
        _context = context;
    }

    // GET /api/workoutsessions -> calendario: lista ligera, sin ejercicios
    [HttpGet]
    public async Task<ActionResult<IEnumerable<WorkoutSessionDto>>> GetAll()
    {
        var userId = User.GetUserId();

        var sessions = await _context.WorkoutSessions
            .Where(s => s.UserId == userId)
            .Include(s => s.SessionRoutines)
                .ThenInclude(sr => sr.Routine)
            .OrderByDescending(s => s.Date)
            .ToListAsync();

        return Ok(sessions.Select(s => MapToDto(s, includeExercises: false)));
    }

    // GET /api/workoutsessions/5 -> detalle completo, con rutinas, ejercicios y series
    [HttpGet("{id}")]
    public async Task<ActionResult<WorkoutSessionDto>> GetById(int id)
    {
        var session = await LoadFullSessionAsync(id, User.GetUserId());

        return session is null ? NotFound() : Ok(await DetailAsync(session));
    }

    // POST /api/workoutsessions -> crea el entreno; si lleva RoutineId, carga los ejercicios de esa rutina
    [HttpPost]
    public async Task<ActionResult<WorkoutSessionDto>> Create(CreateWorkoutSessionDto dto)
    {
        var userId = User.GetUserId();

        // Registro a posteriori (calendario): sin hora de inicio y ya terminado, con la duración a mano
        var session = new WorkoutSession
        {
            UserId = userId,
            Date = dto.Date,
            DurationMinutes = dto.DurationMinutes,
            Status = SessionStatus.Finished
        };

        if (dto.RoutineId is not null)
        {
            var routine = await FindOwnedRoutineAsync(dto.RoutineId.Value, userId);

            if (routine is null)
            {
                return BadRequest(new { error = "La rutina indicada no existe." });
            }

            AppendRoutine(session, routine);
        }

        _context.WorkoutSessions.Add(session);
        await _context.SaveChangesAsync();

        var created = await LoadFullSessionAsync(session.Id, userId);

        return CreatedAtAction(nameof(GetById), new { id = session.Id }, await DetailAsync(created!));
    }

    // POST /api/workoutsessions/start -> empieza un entreno en curso (solo puede haber uno)
    [HttpPost("start")]
    public async Task<ActionResult<WorkoutSessionDto>> Start(StartSessionDto dto)
    {
        var userId = User.GetUserId();

        var active = await _context.WorkoutSessions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.Status == SessionStatus.InProgress);

        if (active is not null)
        {
            return Conflict(new { error = "Ya tienes un entreno en curso.", activeSessionId = active.Id });
        }

        var today = _clock.Today;
        var date = dto.Date ?? today;
        if (date < today.AddDays(-1) || date > today.AddDays(1))
        {
            return BadRequest(new { error = "La fecha del entreno no es válida." });
        }

        var session = new WorkoutSession
        {
            UserId = userId,
            Date = date,
            StartedAt = DateTime.UtcNow,
            Status = SessionStatus.InProgress
        };

        foreach (var routineId in dto.RoutineIds.Distinct())
        {
            var routine = await FindOwnedRoutineAsync(routineId, userId);
            if (routine is null)
            {
                return BadRequest(new { error = "La rutina indicada no existe." });
            }

            AppendRoutine(session, routine);
        }

        _context.WorkoutSessions.Add(session);
        await _context.SaveChangesAsync();

        var created = await LoadFullSessionAsync(session.Id, userId);

        return CreatedAtAction(nameof(GetById), new { id = session.Id }, await DetailAsync(created!));
    }

    // GET /api/workoutsessions/active -> el entreno en curso, o 204 si no hay
    [HttpGet("active")]
    public async Task<ActionResult<WorkoutSessionDto>> GetActive()
    {
        var userId = User.GetUserId();

        var id = await _context.WorkoutSessions
            .Where(s => s.UserId == userId && s.Status == SessionStatus.InProgress)
            .OrderByDescending(s => s.StartedAt)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync();

        if (id is null)
        {
            return NoContent();
        }

        return Ok(await DetailAsync((await LoadFullSessionAsync(id.Value, userId))!));
    }

    // POST /api/workoutsessions/5/finish -> termina el entreno y devuelve el resumen
    [HttpPost("{id}/finish")]
    public async Task<ActionResult<SessionSummaryDto>> Finish(int id, FinishSessionDto dto)
    {
        var userId = User.GetUserId();
        var session = await LoadFullSessionAsync(id, userId);

        if (session is null)
        {
            return NotFound();
        }

        if (session.Status == SessionStatus.Finished)
        {
            return Conflict(new { error = "Este entreno ya está terminado." });
        }

        var now = DateTime.UtcNow;
        var finishedAt = dto.FinishedAt ?? now;
        var startedAt = session.StartedAt ?? now;

        if (finishedAt < startedAt || finishedAt > now.AddMinutes(5))
        {
            return BadRequest(new { error = "La hora de fin no es válida." });
        }

        await FinishCoreAsync(session, userId, finishedAt, dto.SessionRpe, dto.Notes);
        await _context.SaveChangesAsync();

        return Ok(await SessionSummaryService.BuildAsync(_context, session));
    }

    // GET /api/workoutsessions/5/summary
    [HttpGet("{id}/summary")]
    public async Task<ActionResult<SessionSummaryDto>> GetSummary(int id)
    {
        var session = await LoadFullSessionAsync(id, User.GetUserId());

        return session is null ? NotFound() : Ok(await SessionSummaryService.BuildAsync(_context, session));
    }

    // POST /api/workoutsessions/5/routines -> añade otra rutina al entreno: sus ejercicios se suman al final
    [HttpPost("{sessionId}/routines")]
    public async Task<ActionResult<WorkoutSessionDto>> AddRoutine(int sessionId, AddSessionRoutineDto dto)
    {
        var userId = User.GetUserId();

        var session = await _context.WorkoutSessions
            .Include(s => s.SessionExercises)
            .Include(s => s.SessionRoutines)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId);

        if (session is null)
        {
            return NotFound();
        }

        if (session.SessionRoutines.Any(sr => sr.RoutineId == dto.RoutineId))
        {
            return Conflict(new { error = "Esa rutina ya está en este entreno." });
        }

        var routine = await FindOwnedRoutineAsync(dto.RoutineId, userId);

        if (routine is null)
        {
            return BadRequest(new { error = "La rutina indicada no existe." });
        }

        AppendRoutine(session, routine);
        await _context.SaveChangesAsync();

        var updated = await LoadFullSessionAsync(sessionId, userId);

        return Ok(await DetailAsync(updated!));
    }

    // POST /api/workoutsessions/5/exercises -> añade un ejercicio suelto (entreno libre o extra fuera de la rutina)
    [HttpPost("{sessionId}/exercises")]
    public async Task<ActionResult<SessionExerciseDto>> AddExercise(int sessionId, AddSessionExerciseDto dto)
    {
        var userId = User.GetUserId();

        var session = await _context.WorkoutSessions
            .Include(s => s.SessionExercises)
            .FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId);

        if (session is null)
        {
            return NotFound();
        }

        // Solo ejercicios propios (antes bastaba con que existiera, aunque fuera de otro usuario)
        var exercise = await _context.Exercises
            .FirstOrDefaultAsync(e => e.Id == dto.ExerciseId && e.UserId == userId);

        if (exercise is null)
        {
            return BadRequest(new { error = "El ejercicio indicado no existe." });
        }

        var nextOrder = session.SessionExercises.Count == 0
            ? 0
            : session.SessionExercises.Max(se => se.Order) + 1;

        var sessionExercise = new SessionExercise
        {
            WorkoutSessionId = sessionId,
            ExerciseId = dto.ExerciseId,
            Order = nextOrder
        };

        _context.SessionExercises.Add(sessionExercise);
        await _context.SaveChangesAsync();

        return Ok(new SessionExerciseDto
        {
            Id = sessionExercise.Id,
            ExerciseId = exercise.Id,
            ExerciseName = exercise.Name,
            ExerciseType = exercise.Type,
            Order = sessionExercise.Order,
            LoadMode = exercise.LoadMode,
            BodyweightFactor = exercise.BodyweightFactor,
            IsUnilateral = exercise.IsUnilateral,
            Sets = new List<WorkoutSetDto>()
        });
    }

    // POST /api/workoutsessions/5/exercises/12/sets -> registra una serie (los campos dependen del tipo de ejercicio)
    [HttpPost("{sessionId}/exercises/{sessionExerciseId}/sets")]
    public async Task<ActionResult<WorkoutSetDto>> AddSet(int sessionId, int sessionExerciseId, CreateWorkoutSetDto dto)
    {
        var userId = User.GetUserId();

        var sessionExercise = await _context.SessionExercises
            .Include(se => se.WorkoutSession)
            .Include(se => se.Exercise)
            .Include(se => se.Sets)
            .FirstOrDefaultAsync(se =>
                se.Id == sessionExerciseId &&
                se.WorkoutSessionId == sessionId &&
                se.WorkoutSession!.UserId == userId);

        if (sessionExercise is null)
        {
            return NotFound();
        }

        var exercise = sessionExercise.Exercise!;
        var type = exercise.Type;
        var validationError = ValidateSet(exercise, dto);

        if (validationError is not null)
        {
            return BadRequest(new { error = validationError });
        }

        var nextSetNumber = sessionExercise.Sets.Count == 0
            ? 1
            : sessionExercise.Sets.Max(s => s.SetNumber) + 1;

        var set = new WorkoutSet
        {
            SessionExerciseId = sessionExerciseId,
            SetNumber = nextSetNumber,
            // En fuerza, sin peso = 0; en tiempo es opcional de verdad y en "solo repeticiones" no existe
            Weight = type == ExerciseType.Time ? dto.Weight
                : exercise.LoadMode == LoadMode.RepsOnly ? null
                : dto.Weight ?? 0,
            Reps = dto.Reps,
            DurationSeconds = dto.DurationSeconds,
            DistanceKm = dto.DistanceKm,
            CreatedAt = DateTime.UtcNow
        };

        _context.WorkoutSets.Add(set);
        await _context.SaveChangesAsync();

        var timeline = await BodyWeightTimeline.ForUserAsync(_context, userId);

        return Ok(MapSet(set, exercise, timeline.On(sessionExercise.WorkoutSession!.Date)));
    }

    // GET /api/workoutsessions/progress/3 -> histórico de un ejercicio para la gráfica (un punto por día)
    [HttpGet("progress/{exerciseId}")]
    public async Task<ActionResult<IEnumerable<ExerciseProgressPointDto>>> GetProgress(int exerciseId)
    {
        var userId = User.GetUserId();

        var exercise = await _context.Exercises
            .FirstOrDefaultAsync(e => e.Id == exerciseId && e.UserId == userId);

        if (exercise is null)
        {
            return NotFound();
        }

        var data = await _context.WorkoutSets
            .Where(set =>
                set.SessionExercise!.ExerciseId == exerciseId &&
                set.SessionExercise.WorkoutSession!.UserId == userId)
            .Select(set => new
            {
                set.SessionExercise!.WorkoutSession!.Date,
                set.Weight,
                set.Reps,
                set.DurationSeconds,
                set.DistanceKm
            })
            .ToListAsync();

        var isTime = exercise.Type == ExerciseType.Time;
        var timeline = await BodyWeightTimeline.ForUserAsync(_context, userId);

        // En los ejercicios de tiempo el peso es un extra, sin fórmulas
        decimal? Load(DateOnly date, decimal? weight) => isTime
            ? weight
            : LoadCalculator.EffectiveLoad(
                exercise.LoadMode, exercise.IsUnilateral, exercise.BodyweightFactor, weight, timeline.On(date));

        var progress = data
            .GroupBy(x => x.Date)
            .Select(g => new ExerciseProgressPointDto
            {
                Date = g.Key,
                MaxWeight = g.Max(x => Load(x.Date, x.Weight) ?? 0),
                TotalVolume = g.Sum(x => LoadCalculator.Volume(Load(x.Date, x.Weight), x.Reps, exercise.IsUnilateral)),
                MaxDurationSeconds = isTime ? g.Max(x => x.DurationSeconds ?? 0) : null,
                TotalDurationSeconds = isTime ? g.Sum(x => x.DurationSeconds ?? 0) : null,
                TotalDistanceKm = isTime ? g.Sum(x => x.DistanceKm ?? 0) : null
            })
            .OrderBy(p => p.Date)
            .ToList();

        return Ok(progress);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, UpdateWorkoutSessionDto dto)
    {
        var userId = User.GetUserId();

        var session = await _context.WorkoutSessions
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId);

        if (session is null)
        {
            return NotFound();
        }

        session.DurationMinutes = dto.DurationMinutes;
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = User.GetUserId();

        var session = await _context.WorkoutSessions
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId);

        if (session is null)
        {
            return NotFound();
        }

        _context.WorkoutSessions.Remove(session);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    // PUT /api/workoutsessions/5/exercises/9/status -> terminar, saltar o reabrir un ejercicio (idempotente)
    [HttpPut("{sessionId}/exercises/{sessionExerciseId}/status")]
    public async Task<ActionResult<SessionExerciseDto>> SetExerciseStatus(int sessionId, int sessionExerciseId, SetExerciseStatusDto dto)
    {
        var userId = User.GetUserId();
        var session = await LoadFullSessionAsync(sessionId, userId);
        var item = session?.SessionExercises.FirstOrDefault(se => se.Id == sessionExerciseId);
        if (session is null || item is null)
        {
            return NotFound();
        }

        if (session.Status == SessionStatus.Finished)
        {
            return Conflict(new { error = "Este entreno ya está terminado." });
        }

        ApplyStatus(item, dto.Status, DateTime.UtcNow);
        await _context.SaveChangesAsync();

        return Ok(MapToDto(session, includeExercises: true).Exercises.First(e => e.Id == item.Id));
    }

    // PUT /api/workoutsessions/5/exercises/9/replace -> cambia el ejercicio por otro (máquina ocupada o que no hay)
    [HttpPut("{sessionId}/exercises/{sessionExerciseId}/replace")]
    public async Task<ActionResult<SessionExerciseDto>> ReplaceExercise(int sessionId, int sessionExerciseId, ReplaceSessionExerciseDto dto)
    {
        var userId = User.GetUserId();
        var session = await LoadFullSessionAsync(sessionId, userId);
        var item = session?.SessionExercises.FirstOrDefault(se => se.Id == sessionExerciseId);
        if (session is null || item is null)
        {
            return NotFound();
        }

        if (session.Status == SessionStatus.Finished)
        {
            return Conflict(new { error = "Este entreno ya está terminado." });
        }

        var replacement = await _context.Exercises.FirstOrDefaultAsync(e => e.Id == dto.ExerciseId && e.UserId == userId);
        if (replacement is null)
        {
            return BadRequest(new { error = "El ejercicio indicado no existe." });
        }

        if (item.ExerciseId != replacement.Id)
        {
            // Las series son de un ejercicio concreto: cambiarlo debajo las dejaría atribuidas a otro
            if (item.Sets.Count > 0)
            {
                return Conflict(new { error = "Este ejercicio ya tiene series. Quítalas antes de cambiarlo por otro." });
            }

            Swap(item, item.Exercise?.Type, replacement);
            await _context.SaveChangesAsync();
        }

        return Ok(MapToDto(session, includeExercises: true).Exercises.First(e => e.Id == item.Id));
    }

    /// <summary>Pone otro ejercicio en el mismo hueco: conserva el orden, el descanso y las notas; el objetivo solo si es del mismo tipo.</summary>
    private static void Swap(SessionExercise item, ExerciseType? oldType, Exercise replacement)
    {
        item.ExerciseId = replacement.Id;
        item.Exercise = replacement;
        if (oldType is not null && oldType != replacement.Type)
        {
            item.TargetSets = item.TargetRepsMin = item.TargetRepsMax = item.TargetRir = item.TargetSeconds = null;
        }
    }

    private static void ApplyStatus(SessionExercise item, ExerciseStatus status, DateTime now, DateTime? completedAt = null)
    {
        if (item.Status == status && (status == ExerciseStatus.Pending || item.CompletedAt is not null)) return;
        item.Status = status;
        item.CompletedAt = status == ExerciseStatus.Pending ? null : completedAt ?? now;
    }

    [HttpDelete("{sessionId}/exercises/{sessionExerciseId}")]
    public async Task<IActionResult> DeleteExercise(int sessionId, int sessionExerciseId)
    {
        var userId = User.GetUserId();

        var sessionExercise = await _context.SessionExercises
            .Include(se => se.WorkoutSession)
            .FirstOrDefaultAsync(se =>
                se.Id == sessionExerciseId &&
                se.WorkoutSessionId == sessionId &&
                se.WorkoutSession!.UserId == userId);

        if (sessionExercise is null)
        {
            return NotFound();
        }

        _context.SessionExercises.Remove(sessionExercise);
        await _context.SaveChangesAsync();

        return NoContent();
    }

    [HttpDelete("{sessionId}/exercises/{sessionExerciseId}/sets/{setId}")]
    public async Task<IActionResult> DeleteSet(int sessionId, int sessionExerciseId, int setId)
    {
        var userId = User.GetUserId();

        var set = await _context.WorkoutSets
            .Include(s => s.SessionExercise)
                .ThenInclude(se => se!.WorkoutSession)
            .FirstOrDefaultAsync(s =>
                s.Id == setId &&
                s.SessionExerciseId == sessionExerciseId &&
                s.SessionExercise!.WorkoutSessionId == sessionId &&
                s.SessionExercise.WorkoutSession!.UserId == userId);

        if (set is null)
        {
            return NotFound();
        }

        _context.WorkoutSets.Remove(set);
        await _context.SaveChangesAsync();

        // Renumerar las series restantes para que queden consecutivas (1, 2, 3...)
        var remainingSets = await _context.WorkoutSets
            .Where(s => s.SessionExerciseId == sessionExerciseId)
            .OrderBy(s => s.SetNumber)
            .ToListAsync();

        for (int i = 0; i < remainingSets.Count; i++)
        {
            remainingSets[i].SetNumber = i + 1;
        }

        await _context.SaveChangesAsync();

        return NoContent();
    }

    /// <summary>Cierra el entreno: hora de fin, duración, peso del día, dureza y el hábito del gimnasio. No guarda.</summary>
    private async Task FinishCoreAsync(WorkoutSession session, int userId, DateTime finishedAt, int? rpe, string? notes)
    {
        var startedAt = session.StartedAt ?? finishedAt;
        var timeline = await BodyWeightTimeline.ForUserAsync(_context, userId);

        session.FinishedAt = finishedAt;
        session.Status = SessionStatus.Finished;
        session.SessionRpe = rpe;
        session.Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        session.BodyWeightKg = timeline.On(session.Date);
        session.DurationMinutes = Math.Clamp((int)Math.Round((finishedAt - startedAt).TotalMinutes, MidpointRounding.AwayFromZero), 1, 600);

        await HabitAutoCheck.MarkAsync(_context, userId, session.Date);
    }

    // PUT /api/workoutsessions/offline/{clientId} -> un entreno apuntado sin conexión, entero e idempotente
    [HttpPut("offline/{clientId}")]
    public async Task<ActionResult<WorkoutSessionDto>> SyncOffline(string clientId, OfflineSessionDto dto)
    {
        var userId = User.GetUserId();
        if (!OfflineIdFormat.IsMatch(clientId))
        {
            return BadRequest(new { error = "Identificador no válido." });
        }

        // Ya llegó (se perdió la respuesta, o se reenvía): el resultado es el que ya hay
        var existing = await _context.WorkoutSessions
            .Where(s => s.UserId == userId && s.ClientId == clientId)
            .Select(s => (int?)s.Id)
            .FirstOrDefaultAsync();
        if (existing is not null)
        {
            var current = (await LoadFullSessionAsync(existing.Value, userId))!;
            if (current.Status == SessionStatus.Finished)
            {
                return Ok(await DetailAsync(current));
            }
        }

        var now = DateTime.UtcNow;
        var today = _clock.Today;
        if (dto.Date < today.AddDays(-14) || dto.Date > today.AddDays(1))
        {
            return BadRequest(new { error = "La fecha del entreno no es válida." });
        }

        var session = existing is not null
            ? await LoadFullSessionAsync(existing.Value, userId)
            : dto.SessionId is { } sessionId ? await LoadFullSessionAsync(sessionId, userId) : null;

        // Ya apuntado como otro entreno sin conexión: este es distinto
        if (session is { ClientId: not null } && session.ClientId != clientId)
        {
            session = null;
        }

        if (session is { Status: SessionStatus.Finished })
        {
            // Terminado desde otro sitio mientras tanto: no se pisa
            return Ok(await DetailAsync(session));
        }

        if (session is null)
        {
            // Solo puede haber un entreno en curso; uno terminado no molesta
            if (dto.FinishedAt is null && await _context.WorkoutSessions
                    .AnyAsync(s => s.UserId == userId && s.Status == SessionStatus.InProgress))
            {
                return Conflict(new { error = "Ya tienes un entreno en curso." });
            }

            session = new WorkoutSession
            {
                UserId = userId,
                Date = dto.Date,
                StartedAt = Clamp(dto.StartedAt ?? now, now),
                Status = SessionStatus.InProgress
            };

            foreach (var routineId in dto.RoutineIds.Distinct())
            {
                var routine = await FindOwnedRoutineAsync(routineId, userId);
                if (routine is null)
                {
                    return BadRequest(new { error = "La rutina indicada no existe." });
                }

                AppendRoutine(session, routine);
            }

            _context.WorkoutSessions.Add(session);
        }

        session.ClientId = clientId;

        var wantedIds = dto.Exercises.Select(x => x.ExerciseId)
            .Concat(dto.Exercises.Where(x => x.ReplacesExerciseId is not null).Select(x => x.ReplacesExerciseId!.Value))
            .Distinct().ToList();
        var owned = (await _context.Exercises
            .Where(e => e.UserId == userId && wantedIds.Contains(e.Id))
            .ToListAsync()).ToDictionary(e => e.Id);

        var matched = new HashSet<SessionExercise>();
        foreach (var item in dto.Exercises)
        {
            if (!owned.TryGetValue(item.ExerciseId, out var exercise))
            {
                return BadRequest(new { error = "El ejercicio indicado no existe." });
            }

            // El mismo ejercicio puede estar dos veces (dos rutinas): se empareja por orden
            var target = session.SessionExercises
                .Where(se => se.ExerciseId == item.ExerciseId && !matched.Contains(se))
                .OrderBy(se => se.Order)
                .FirstOrDefault();

            // «Cambiar por otro» hecho en el móvil: ocupa el hueco del ejercicio que había en el servidor
            if (target is null && item.ReplacesExerciseId is { } replaced)
            {
                target = session.SessionExercises
                    .Where(se => se.ExerciseId == replaced && !matched.Contains(se) && se.Sets.Count == 0)
                    .OrderBy(se => se.Order)
                    .FirstOrDefault();
                if (target is not null)
                {
                    Swap(target, owned.GetValueOrDefault(replaced)?.Type, exercise);
                }
            }
            if (target is null)
            {
                target = new SessionExercise
                {
                    ExerciseId = item.ExerciseId,
                    Order = session.SessionExercises.Count == 0 ? 0 : session.SessionExercises.Max(se => se.Order) + 1
                };
                session.SessionExercises.Add(target);
            }

            matched.Add(target);
            if (item.Status is { } wanted)
            {
                ApplyStatus(target, wanted, now, item.CompletedAt is { } at ? Clamp(at, now) : null);
            }

            // Lo apuntado en el móvil es lo que vale: se deja exactamente esa lista de series
            _context.WorkoutSets.RemoveRange(target.Sets.ToList());
            target.Sets.Clear();
            var number = 1;
            foreach (var set in item.Sets)
            {
                if (ValidateSet(exercise, set) is { } error)
                {
                    return BadRequest(new { error });
                }

                target.Sets.Add(new WorkoutSet
                {
                    SetNumber = number++,
                    Weight = exercise.Type == ExerciseType.Time ? set.Weight
                        : exercise.LoadMode == LoadMode.RepsOnly ? null
                        : set.Weight ?? 0,
                    Reps = set.Reps,
                    DurationSeconds = set.DurationSeconds,
                    DistanceKm = set.DistanceKm,
                    CreatedAt = Clamp(set.CreatedAt ?? now, now)
                });
            }
        }

        // La lista del móvil es la que vale: lo que quitó (o cambió por otro) allí no se queda aquí
        foreach (var leftover in session.SessionExercises.Where(se => se.Id != 0 && !matched.Contains(se)).ToList())
        {
            _context.SessionExercises.Remove(leftover);
            session.SessionExercises.Remove(leftover);
        }

        if (dto.FinishedAt is { } finished && session.Status == SessionStatus.InProgress)
        {
            var startedAt = session.StartedAt ?? finished;
            await FinishCoreAsync(session, userId, finished < startedAt ? startedAt : Clamp(finished, now), dto.SessionRpe, dto.Notes);
        }

        await _context.SaveChangesAsync();
        return Ok(await DetailAsync((await LoadFullSessionAsync(session.Id, userId))!));
    }

    /// <summary>Un reloj del móvil adelantado no pone nada en el futuro.</summary>
    private static DateTime Clamp(DateTime value, DateTime now)
    {
        var utc = value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
        return utc > now ? now : utc;
    }

    private static readonly System.Text.RegularExpressions.Regex OfflineIdFormat = new("^[A-Za-z0-9-]{8,40}$");

    // ── Ayudantes ───────────────────────────────────────────

    private Task<WorkoutSession?> LoadFullSessionAsync(int id, int userId) =>
        _context.WorkoutSessions
            .Where(s => s.Id == id && s.UserId == userId)
            .Include(s => s.SessionRoutines)
                .ThenInclude(sr => sr.Routine)
            .Include(s => s.SessionExercises)
                .ThenInclude(se => se.Exercise)
            .Include(s => s.SessionExercises)
                .ThenInclude(se => se.Sets)
            .AsSplitQuery() // varias consultas pequeñas en vez de un JOIN que multiplica filas
            .FirstOrDefaultAsync();

    /// <summary>Detalle del entreno con la carga efectiva de cada serie ya calculada.</summary>
    private async Task<WorkoutSessionDto> DetailAsync(WorkoutSession session)
    {
        var timeline = await BodyWeightTimeline.ForUserAsync(_context, session.UserId);
        var suggestions
 = await SuggestionLoader.LoadAsync(
            _context, session.UserId, session.Date, session.Id, session.SessionExercises);

        return MapToDto(session, includeExercises: true, timeline.On(session.Date), suggestions);
    }

    private Task<Routine?> FindOwnedRoutineAsync(int routineId, int userId) =>
        _context.Routines
            .Include(r => r.RoutineExercises)
            .FirstOrDefaultAsync(r => r.Id == routineId && r.UserId == userId);

    /// <summary>Copia los ejercicios de la rutina al final del entreno y registra la rutina en él.</summary>
    private static void AppendRoutine(WorkoutSession session, Routine routine)
    {
        var nextOrder = session.SessionExercises.Count == 0
            ? 0
            : session.SessionExercises.Max(se => se.Order) + 1;

        foreach (var routineExercise in routine.RoutineExercises.OrderBy(re => re.Order))
        {
            session.SessionExercises.Add(new SessionExercise
            {
                ExerciseId = routineExercise.ExerciseId,
                Order = nextOrder++,
                TargetSets = routineExercise.TargetSets,
                TargetRepsMin = routineExercise.TargetRepsMin,
                TargetRepsMax = routineExercise.TargetRepsMax,
                TargetRir = routineExercise.TargetRir,
                TargetSeconds = routineExercise.TargetSeconds,
                RestSeconds = routineExercise.RestSeconds,
                Notes = routineExercise.Notes,
                SupersetGroup = routineExercise.SupersetGroup
            });
        }

        var nextRoutineOrder = session.SessionRoutines.Count == 0
            ? 0
            : session.SessionRoutines.Max(sr => sr.Order) + 1;

        session.SessionRoutines.Add(new WorkoutSessionRoutine
        {
            RoutineId = routine.Id,
            Order = nextRoutineOrder
        });
    }

    /// <summary>Qué campos exige cada tipo de ejercicio. Devuelve el mensaje de error o null si es válida.</summary>
    private static string? ValidateSet(Exercise exercise, CreateWorkoutSetDto dto) => exercise.Type switch
    {
        _ when dto.Weight < 0 && (exercise.Type != ExerciseType.Strength || exercise.LoadMode != LoadMode.Bodyweight) =>
            "El peso solo puede ser negativo en ejercicios de peso corporal (asistencia).",
        ExerciseType.Strength when dto.Reps is null =>
            "Indica las repeticiones de la serie.",
        ExerciseType.Strength when dto.DurationSeconds is not null || dto.DistanceKm is not null =>
            "Un ejercicio de fuerza no lleva tiempo ni distancia.",
        ExerciseType.Time when dto.DurationSeconds is null =>
            "Indica la duración de la serie.",
        ExerciseType.Time when dto.Reps is not null =>
            "Un ejercicio de tiempo no lleva repeticiones.",
        _ => null
    };

    private static WorkoutSetDto MapSet(WorkoutSet set, Exercise? exercise, decimal? bodyWeightKg) => new()
    {
        EffectiveLoadKg = exercise is { Type: ExerciseType.Strength }
            ? LoadCalculator.EffectiveLoad(exercise, set, bodyWeightKg)
            : null,
        VolumeKg = exercise is { Type: ExerciseType.Strength }
            ? LoadCalculator.Volume(exercise, set, bodyWeightKg)
            : 0,
        Id = set.Id,
        SetNumber = set.SetNumber,
        Weight = set.Weight,
        Reps = set.Reps,
        DurationSeconds = set.DurationSeconds,
        DistanceKm = set.DistanceKm
    };

    private static WorkoutSessionDto MapToDto(
        WorkoutSession session, bool includeExercises, decimal? bodyWeightKg = null,
        Dictionary<int, ProgressionSuggestion>? suggestions = null)
    {
        var routines = session.SessionRoutines
            .Where(sr => sr.Routine is not null)
            .OrderBy(sr => sr.Order)
            .Select(sr => new SessionRoutineDto { Id = sr.RoutineId, Name = sr.Routine!.Name })
            .ToList();

        return new WorkoutSessionDto
        {
            Id = session.Id,
            Date = session.Date,
            Routines = routines,
            RoutineId = routines.FirstOrDefault()?.Id,
            RoutineName = routines.Count == 0 ? null : string.Join(" + ", routines.Select(r => r.Name)),
            DurationMinutes = session.DurationMinutes,
            Status = session.Status,
            StartedAt = session.StartedAt,
            FinishedAt = session.FinishedAt,
            SessionRpe = session.SessionRpe,
            Notes = session.Notes,
            LastSetAt = includeExercises
                ? session.SessionExercises.SelectMany(se => se.Sets).Max(s => s.CreatedAt)
                : null,
            BodyWeightKg = session.BodyWeightKg ?? bodyWeightKg,
            Exercises = includeExercises
                ? session.SessionExercises
                    .OrderBy(se => se.Order)
                    .Select(se => new SessionExerciseDto
                    {
                        Id = se.Id,
                        ExerciseId = se.ExerciseId,
                        ExerciseName = se.Exercise?.Name ?? string.Empty,
                        ExerciseType = se.Exercise?.Type ?? ExerciseType.Strength,
                        Order = se.Order,
                        TargetSets = se.TargetSets,
                        TargetRepsMin = se.TargetRepsMin,
                        TargetRepsMax = se.TargetRepsMax,
                        TargetRir = se.TargetRir,
                        TargetSeconds = se.TargetSeconds,
                        RestSeconds = se.RestSeconds,
                        Notes = se.Notes,
                        SupersetGroup = se.SupersetGroup,
                        Status = se.Status,
                        CompletedAt = se.CompletedAt,
                        SuggestedWeight = suggestions?.GetValueOrDefault(se.Id)?.Weight,
                        SuggestedReps = suggestions?.GetValueOrDefault(se.Id)?.Reps,
                        SuggestionReason = suggestions?.GetValueOrDefault(se.Id)?.Reason,
                        LoadMode = se.Exercise?.LoadMode ?? LoadMode.External,

                        BodyweightFactor = se.Exercise?.BodyweightFactor,
                        IsUnilateral = se.Exercise?.IsUnilateral ?? false,
                        Sets = se.Sets
                            .OrderBy(s => s.SetNumber)
                            .Select(s => MapSet(s, se.Exercise, bodyWeightKg))
                            .ToList()

                    })
                    .ToList()
                : new List<SessionExerciseDto>()
        };
    }
}
