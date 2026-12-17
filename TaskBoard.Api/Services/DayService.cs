using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

/// <summary>Reglas del horario del día, comunes a la API REST y al conector.</summary>
public class DayService(AppDbContext context)
{
    public const int MaxBlocks = 30;

    public async Task<DayDto> GetAsync(int userId, DateOnly date)
    {
        var plan = await context.DayPlans
            .AsNoTracking()
            .Include(p => p.Blocks)
            .FirstOrDefaultAsync(p => p.UserId == userId && p.Date == date);

        var ids = plan?.Blocks.Select(b => (int?)b.Id).ToList() ?? [];
        var entries = (await context.TimeEntries.AsNoTracking().Where(e => ids.Contains(e.DayBlockId)).ToListAsync())
            .ToLookup(e => e.DayBlockId!.Value);

        BlockDto WithTime(DayBlock block)
        {
            var dto = Map(block);
            dto.TrackedSeconds = (int)entries[block.Id].Where(e => e.StoppedAt != null)
                .Sum(e => (e.StoppedAt!.Value - e.StartedAt).TotalSeconds);
            dto.ActiveStartedAt = entries[block.Id].FirstOrDefault(e => e.StoppedAt == null)?.StartedAt;
            return dto;
        }

        return new DayDto
        {
            Date = date,
            Exists = plan is not null,
            Note = plan?.Note,
            CreatedBy = plan?.CreatedBy ?? ItemSource.App,
            Blocks = plan?.Blocks.OrderBy(b => b.Start).ThenBy(b => b.Id).Select(WithTime).ToList() ?? []
        };
    }

    public static BlockDto Map(DayBlock b) => new()
    {
        Id = b.Id,
        Start = b.Start,
        End = b.End,
        Title = b.Title,
        Kind = b.Kind,
        AreaId = b.AreaId,
        TaskItemId = b.TaskItemId,
        RoutineId = b.RoutineId,
        HabitId = b.HabitId,
        PlannedMinutes = b.PlannedMinutes,
        Status = b.Status,
        Details = b.Details
    };

    /// <summary>Crea o sustituye el plan entero de un día.</summary>
    public async Task<DayDto> PlanAsync(
        int userId, DateOnly date, string? note, IReadOnlyList<SaveBlockDto> blocks, bool replace, ItemSource source)
    {
        if (blocks.Count > MaxBlocks) throw new RuleException($"Como mucho {MaxBlocks} bloques al día.");

        var built = new List<DayBlock>();
        foreach (var dto in blocks)
        {
            var block = new DayBlock();
            await ApplyAsync(userId, block, dto);
            built.Add(block);
        }
        CheckOverlaps(built);

        var plan = await FindAsync(userId, date);
        if (plan is null)
        {
            plan = new DayPlan { UserId = userId, Date = date, CreatedBy = source };
            context.DayPlans.Add(plan);
        }
        else
        {
            var oldIds = plan.Blocks.Select(b => (int?)b.Id).ToList();
            var tracked = await context.TimeEntries.Where(e => oldIds.Contains(e.DayBlockId)).ToListAsync();
            if (!replace && (tracked.Count > 0 || plan.Blocks.Any(b => b.Status != BlockStatus.Pending)))
                throw new RuleException("Ese día ya tiene bloques empezados o tiempo registrado. " +
                                        "Cambia solo el bloque que haga falta o usa reemplazar=true.");
            // El tiempo se conserva con su tarea y pasa al bloque nuevo equivalente, si lo hay
            foreach (var entry in tracked)
            {
                var old = plan.Blocks.First(b => b.Id == entry.DayBlockId);
                entry.DayBlockId = null;
                entry.DayBlock = built.FirstOrDefault(b => entry.TaskItemId != null && b.TaskItemId == entry.TaskItemId)
                    ?? built.FirstOrDefault(b => entry.AreaId != null && b.AreaId == entry.AreaId)
                    ?? built.FirstOrDefault(b => b.Title == old.Title);
            }
            context.DayBlocks.RemoveRange(plan.Blocks);
            plan.Blocks = [];
        }

        plan.Note = Note(note);
        plan.Blocks.AddRange(built);
        await context.SaveChangesAsync();
        return await GetAsync(userId, date);
    }

    public async Task SetNoteAsync(int userId, DateOnly date, string? note)
    {
        var plan = await FindAsync(userId, date);
        if (plan is null) context.DayPlans.Add(plan = new DayPlan { UserId = userId, Date = date });
        plan.Note = Note(note);
        await context.SaveChangesAsync();
    }

    public async Task<BlockDto> AddBlockAsync(int userId, DateOnly date, SaveBlockDto dto)
    {
        var plan = await FindAsync(userId, date);
        if (plan is null) context.DayPlans.Add(plan = new DayPlan { UserId = userId, Date = date });
        if (plan.Blocks.Count >= MaxBlocks) throw new RuleException($"Como mucho {MaxBlocks} bloques al día.");

        var block = new DayBlock();
        await ApplyAsync(userId, block, dto);
        plan.Blocks.Add(block);
        CheckOverlaps(plan.Blocks);
        await context.SaveChangesAsync();
        return Map(block);
    }

    public async Task<BlockDto?> UpdateBlockAsync(int userId, int id, SaveBlockDto dto)
    {
        var block = await FindBlockAsync(userId, id);
        if (block is null) return null;

        await ApplyAsync(userId, block, dto);
        CheckOverlaps(await context.DayBlocks.Where(b => b.DayPlanId == block.DayPlanId).ToListAsync());
        await context.SaveChangesAsync();
        return Map(block);
    }

    public async Task<BlockDto?> SetStatusAsync(int userId, int id, BlockStatus status)
    {
        var block = await FindBlockAsync(userId, id);
        if (block is null) return null;

        block.Status = status;
        await context.SaveChangesAsync();
        return Map(block);
    }

    public async Task<bool> DeleteBlockAsync(int userId, int id)
    {
        var block = await FindBlockAsync(userId, id);
        if (block is null) return false;

        context.DayBlocks.Remove(block);
        await context.SaveChangesAsync();
        return true;
    }

    public Task<DayBlock?> FindBlockAsync(int userId, int id) =>
        context.DayBlocks.FirstOrDefaultAsync(b => b.Id == id && b.DayPlan!.UserId == userId);

    private Task<DayPlan?> FindAsync(int userId, DateOnly date) =>
        context.DayPlans.Include(p => p.Blocks).FirstOrDefaultAsync(p => p.UserId == userId && p.Date == date);

    private async Task ApplyAsync(int userId, DayBlock block, SaveBlockDto dto)
    {
        var title = dto.Title.Trim();
        if (title.Length is 0 or > 200) throw new RuleException("Cada bloque necesita un título de hasta 200 letras.");
        if (dto.End <= dto.Start) throw new RuleException($"«{title}»: la hora de fin debe ser posterior a la de inicio.");
        if (dto.Details?.Length > 4000) throw new RuleException("El detalle no puede pasar de 4.000 letras.");

        // Lo enlazado tiene que ser del usuario
        var areaId = dto.AreaId;
        if (areaId is { } a && !await context.Areas.AnyAsync(x => x.Id == a && x.UserId == userId))
            throw new RuleException("Esa área no existe.");
        if (dto.TaskItemId is { } t)
        {
            var task = await context.Tasks.AsNoTracking().FirstOrDefaultAsync(x => x.Id == t && x.UserId == userId)
                ?? throw new RuleException("Esa tarea no existe.");
            areaId ??= task.AreaId;
        }
        if (dto.RoutineId is { } r && !await context.Routines.AnyAsync(x => x.Id == r && x.UserId == userId))
            throw new RuleException("Esa rutina no existe.");
        if (dto.HabitId is { } h && !await context.Habits.AnyAsync(x => x.Id == h && x.UserId == userId))
            throw new RuleException("Ese hábito no existe.");

        block.Start = dto.Start;
        block.End = dto.End;
        block.Title = title;
        block.Kind = dto.Kind;
        block.AreaId = areaId;
        block.TaskItemId = dto.TaskItemId;
        block.RoutineId = dto.RoutineId;
        block.HabitId = dto.HabitId;
        block.PlannedMinutes = (int)(dto.End - dto.Start).TotalMinutes;
        block.Details = string.IsNullOrWhiteSpace(dto.Details) ? null : dto.Details.Trim();
    }

    private static void CheckOverlaps(IEnumerable<DayBlock> blocks)
    {
        var sorted = blocks.OrderBy(b => b.Start).ToList();
        for (var i = 1; i < sorted.Count; i++)
        {
            if (sorted[i].Start < sorted[i - 1].End)
                throw new RuleException($"«{sorted[i - 1].Title}» y «{sorted[i].Title}» se solapan.");
        }
    }

    private static string? Note(string? note)
    {
        if (note?.Length > 4000) throw new RuleException("La nota no puede pasar de 4.000 letras.");
        return string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }
}
