using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<TaskItem> Tasks { get; set; }
    public DbSet<Area> Areas { get; set; }
    public DbSet<DayPlan> DayPlans { get; set; }
    public DbSet<DayBlock> DayBlocks { get; set; }
    public DbSet<User> Users { get; set; }
    public DbSet<TimeEntry> TimeEntries { get; set; }
    public DbSet<Habit> Habits { get; set; }
    public DbSet<HabitLog> HabitLogs { get; set; }
    public DbSet<Exercise> Exercises { get; set; }
    public DbSet<Routine> Routines { get; set; }
    public DbSet<RoutineExercise> RoutineExercises { get; set; }
    public DbSet<WorkoutSession> WorkoutSessions { get; set; }
    public DbSet<SessionExercise> SessionExercises { get; set; }
    public DbSet<WorkoutSet> WorkoutSets { get; set; }
    public DbSet<WorkoutSessionRoutine> WorkoutSessionRoutines { get; set; }
    public DbSet<RefreshToken> RefreshTokens { get; set; }
    public DbSet<PasswordResetToken> PasswordResetTokens { get; set; }
    public DbSet<SecurityEvent> SecurityEvents { get; set; }
    public DbSet<UserProfile> UserProfiles { get; set; }
    public DbSet<BodyMeasurement> BodyMeasurements { get; set; }
    public DbSet<ApiToken> ApiTokens { get; set; }
    public DbSet<ApiAuditLog> ApiAuditLogs { get; set; }
    public DbSet<UserDashboard> UserDashboards { get; set; }
    public DbSet<BrainNote> BrainNotes { get; set; }
    public DbSet<BrainCapture> BrainCaptures { get; set; }

    /// <summary>
    /// Al borrar una tarea, rutina, hábito o área, sus bloques se quedan sin ese enlace. Se hace aquí
    /// porque SQL Server no admite un SET NULL en cascada con dos caminos desde Users.
    /// </summary>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await UnlinkEntriesAsync(cancellationToken);
        await UnlinkBlocksAsync<TaskItem>(t => t.Id, ids => b => ids.Contains(b.TaskItemId), b => b.TaskItemId = null, cancellationToken);
        await UnlinkBlocksAsync<Routine>(r => r.Id, ids => b => ids.Contains(b.RoutineId), b => b.RoutineId = null, cancellationToken);
        await UnlinkBlocksAsync<Habit>(h => h.Id, ids => b => ids.Contains(b.HabitId), b => b.HabitId = null, cancellationToken);
        await UnlinkBlocksAsync<Area>(a => a.Id, ids => b => ids.Contains(b.AreaId), b => b.AreaId = null, cancellationToken);
        return await base.SaveChangesAsync(cancellationToken);
    }

    private async Task UnlinkBlocksAsync<T>(
        Func<T, int> id,
        Func<List<int?>, System.Linq.Expressions.Expression<Func<DayBlock, bool>>> linked,
        Action<DayBlock> unlink,
        CancellationToken cancellationToken) where T : class
    {
        var deleted = ChangeTracker.Entries<T>()
            .Where(e => e.State == EntityState.Deleted)
            .Select(e => (int?)id(e.Entity))
            .ToList();
        if (deleted.Count == 0) return;

        foreach (var block in await DayBlocks.Where(linked(deleted)).ToListAsync(cancellationToken))
            unlink(block);
    }

    /// <summary>
    /// El tiempo apuntado no se pierde nunca al borrar una tarea, un bloque o un área: solo pierde el enlace.
    /// El de una tarea borrada conserva su área para seguir contando en el plan.
    /// </summary>
    private async Task UnlinkEntriesAsync(CancellationToken cancellationToken)
    {
        var blocks = ChangeTracker.Entries<DayBlock>().Where(e => e.State == EntityState.Deleted)
            .Select(e => (int?)e.Entity.Id).ToList();
        if (blocks.Count > 0)
        {
            foreach (var entry in await TimeEntries.Where(t => blocks.Contains(t.DayBlockId)).ToListAsync(cancellationToken))
            {
                // Al rehacer el día puede que ya esté movido a un bloque nuevo
                if (blocks.Contains(entry.DayBlockId)) entry.DayBlockId = null;
            }
        }

        var tasks = ChangeTracker.Entries<TaskItem>().Where(e => e.State == EntityState.Deleted)
            .ToDictionary(e => (int?)e.Entity.Id, e => e.Entity.AreaId);
        if (tasks.Count > 0)
        {
            var ids = tasks.Keys.ToList();
            foreach (var entry in await TimeEntries.Where(t => ids.Contains(t.TaskItemId)).ToListAsync(cancellationToken))
            {
                // El valor original: EF puede haber vaciado ya el enlace al marcar el borrado
                var taskId = Entry(entry).Property(t => t.TaskItemId).OriginalValue;
                entry.AreaId ??= tasks[taskId];
                entry.TaskItemId = null;
            }
        }

        var areas = ChangeTracker.Entries<Area>().Where(e => e.State == EntityState.Deleted)
            .Select(e => (int?)e.Entity.Id).ToList();
        if (areas.Count > 0)
        {
            foreach (var entry in await TimeEntries.Where(t => areas.Contains(t.AreaId)).ToListAsync(cancellationToken))
                entry.AreaId = null;
        }
    }

   protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<SecurityEvent>(entity =>
    {
        entity.Property(e => e.Type).HasMaxLength(20);
        entity.Property(e => e.Device).HasMaxLength(16);
        entity.Property(e => e.Ip).HasMaxLength(45);
        entity.HasIndex(e => new { e.UserId, e.At });
        entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<RefreshToken>(entity =>
    {
        entity.Property(r => r.TokenHash).HasMaxLength(64); // SHA-256 en hexadecimal
            entity.Property(r => r.DeviceId).HasMaxLength(64);
            entity.Property(r => r.DeviceName).HasMaxLength(60);
        entity.HasIndex(r => r.TokenHash).IsUnique();       // la búsqueda es siempre por hash
        entity.HasOne(r => r.User)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);              // borrar usuario = borrar sus sesiones
    });

    modelBuilder.Entity<PasswordResetToken>(entity =>
    {
        entity.Property(r => r.TokenHash).HasMaxLength(64);
        entity.HasIndex(r => r.TokenHash).IsUnique();
        entity.HasOne(r => r.User)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<Area>(entity =>
    {
        entity.Property(a => a.Name).HasMaxLength(60);
        entity.Property(a => a.Color).HasMaxLength(20);
        entity.Property(a => a.Icon).HasMaxLength(40);
        entity.HasIndex(a => new { a.UserId, a.Name }).IsUnique();
        entity.HasOne(a => a.User)
            .WithMany()
            .HasForeignKey(a => a.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<TaskItem>(entity =>
    {
        entity.Property(t => t.Description).HasMaxLength(2000);
        entity.Property(t => t.Url).HasMaxLength(500);
        entity.Property(t => t.ExternalKey).HasMaxLength(80);
        entity.HasIndex(t => t.UserId);
        entity.HasIndex(t => new { t.UserId, t.ExternalKey }).IsUnique();
        // Sin cascada: SQL Server no admite dos caminos de borrado desde Users
        entity.HasOne(t => t.Area)
            .WithMany()
            .HasForeignKey(t => t.AreaId)
            .OnDelete(DeleteBehavior.ClientSetNull);
        entity.HasOne(t => t.Parent)
            .WithMany()
            .HasForeignKey(t => t.ParentId)
            .OnDelete(DeleteBehavior.ClientCascade);
    });

    modelBuilder.Entity<BrainNote>(entity =>
    {
        entity.HasKey(n => n.Path);
        entity.Property(n => n.Path).HasMaxLength(400);
        // Git distingue mayúsculas en las rutas; la intercalación por defecto de SQL Server, no
        if (Database.IsSqlServer()) entity.Property(n => n.Path).UseCollation("Latin1_General_100_BIN2");
        entity.Property(n => n.Sha).HasMaxLength(64);
        entity.Property(n => n.Title).HasMaxLength(300);
        entity.Property(n => n.Folder).HasMaxLength(400);
    });

    modelBuilder.Entity<BrainCapture>(entity =>
    {
        entity.Property(c => c.ClientId).HasMaxLength(40);
        entity.Property(c => c.Path).HasMaxLength(400);
        entity.Property(c => c.Type).HasMaxLength(20);
        entity.Property(c => c.Text).HasMaxLength(5000);
        entity.Property(c => c.Link).HasMaxLength(2000);
        entity.Property(c => c.Source).HasMaxLength(20);
        entity.HasIndex(c => new { c.UserId, c.ClientId }).IsUnique();
        entity.HasIndex(c => new { c.UserId, c.CreatedAt });
        entity.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<UserDashboard>(entity =>
    {
        entity.HasKey(d => d.UserId);
        entity.HasOne(d => d.User).WithOne().HasForeignKey<UserDashboard>(d => d.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<DayPlan>(entity =>
    {
        entity.Property(p => p.Note).HasMaxLength(4000);
        entity.HasIndex(p => new { p.UserId, p.Date }).IsUnique();
        entity.HasOne(p => p.User)
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<DayBlock>(entity =>
    {
        entity.Property(b => b.Title).HasMaxLength(200);
        entity.Property(b => b.Details).HasMaxLength(4000);
        entity.HasOne(b => b.DayPlan)
            .WithMany(p => p.Blocks)
            .HasForeignKey(b => b.DayPlanId)
            .OnDelete(DeleteBehavior.Cascade);
        entity.HasOne<TaskItem>().WithMany().HasForeignKey(b => b.TaskItemId).OnDelete(DeleteBehavior.ClientSetNull);
        entity.HasOne<Routine>().WithMany().HasForeignKey(b => b.RoutineId).OnDelete(DeleteBehavior.ClientSetNull);
        entity.HasOne<Habit>().WithMany().HasForeignKey(b => b.HabitId).OnDelete(DeleteBehavior.ClientSetNull);
        entity.HasOne<Area>().WithMany().HasForeignKey(b => b.AreaId).OnDelete(DeleteBehavior.ClientSetNull);
    });

    modelBuilder.Entity<TimeEntry>(entity =>
    {
        entity.Property(e => e.Note).HasMaxLength(500);
        entity.HasIndex(e => new { e.UserId, e.StartedAt });
        // Sin cascada: borrar una tarea no puede llevarse las horas ya hechas (ver UnlinkEntriesAsync)
        entity.HasOne(e => e.TaskItem)
            .WithMany(t => t.TimeEntries)
            .HasForeignKey(e => e.TaskItemId)
            .OnDelete(DeleteBehavior.ClientSetNull);
        entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.ClientCascade);
        entity.HasOne(e => e.DayBlock).WithMany().HasForeignKey(e => e.DayBlockId).OnDelete(DeleteBehavior.ClientSetNull);
        entity.HasOne<Area>().WithMany().HasForeignKey(e => e.AreaId).OnDelete(DeleteBehavior.ClientSetNull);
    });

    modelBuilder.Entity<ApiToken>(entity =>
    {
        entity.Property(t => t.Name).HasMaxLength(60);
        entity.Property(t => t.Prefix).HasMaxLength(12);
        entity.Property(t => t.TokenHash).HasMaxLength(32);
        entity.Property(t => t.Scopes).HasMaxLength(300);
        entity.Property(t => t.LastUsedIp).HasMaxLength(45);
        entity.HasIndex(t => t.TokenHash).IsUnique();
        entity.HasOne(t => t.User)
            .WithMany()
            .HasForeignKey(t => t.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<ApiAuditLog>(entity =>
    {
        entity.Property(a => a.Tool).HasMaxLength(80);
        entity.HasIndex(a => new { a.ApiTokenId, a.At });
        entity.HasIndex(a => a.At);
        entity.HasOne(a => a.ApiToken)
            .WithMany()
            .HasForeignKey(a => a.ApiTokenId)
            .OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<UserProfile>(entity =>
    {
        entity.HasIndex(p => p.UserId).IsUnique(); // un perfil por usuario
        entity.Property(p => p.HeightCm).HasPrecision(5, 1);
        entity.HasOne(p => p.User)
            .WithMany()
            .HasForeignKey(p => p.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<BodyMeasurement>(entity =>
    {
        entity.HasIndex(m => new { m.UserId, m.Date }).IsUnique(); // una medición por día
        entity.Property(m => m.WeightKg).HasPrecision(5, 2);
        entity.Property(m => m.WaistCm).HasPrecision(5, 1);
        entity.Property(m => m.NeckCm).HasPrecision(5, 1);
        entity.Property(m => m.HipCm).HasPrecision(5, 1);
        entity.Property(m => m.BodyFatPct).HasPrecision(4, 1);
        entity.Property(m => m.Notes).HasMaxLength(500);
        entity.HasOne(m => m.User)
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    });

    modelBuilder.Entity<Routine>(entity =>
    {
        entity.Property(r => r.Description).HasMaxLength(300);
        entity.Property(r => r.Color).HasMaxLength(20);
    });

    modelBuilder.Entity<WorkoutSession>(entity =>
    {
        entity.Property(s => s.Notes).HasMaxLength(1000);
        entity.Property(s => s.BodyWeightKg).HasPrecision(5, 2);
        entity.HasIndex(s => new { s.UserId, s.Status });
        entity.Property(s => s.ClientId).HasMaxLength(40);
        entity.HasIndex(s => new { s.UserId, s.ClientId })
            .IsUnique()
            .HasFilter("[ClientId] IS NOT NULL");
    });

    modelBuilder.Entity<RoutineExercise>().Property(re => re.Notes).HasMaxLength(300);
    modelBuilder.Entity<SessionExercise>().Property(se => se.Notes).HasMaxLength(300);

    modelBuilder.Entity<Exercise>(entity =>
    {
        entity.Property(e => e.BodyweightFactor).HasPrecision(4, 2);
        entity.Property(e => e.SecondaryMuscleGroups).HasMaxLength(200);
    });

    modelBuilder.Entity<Exercise>()
        .HasOne<User>()
        .WithMany()
        .HasForeignKey(e => e.UserId)
        .OnDelete(DeleteBehavior.Restrict); // evita el error "multiple cascade paths" de SQL Server

    // Precisión explícita del peso: hasta 999.999,99 (equivale a @Column(precision = 8, scale = 2) en JPA)
    modelBuilder.Entity<WorkoutSet>()
        .Property(s => s.Weight)
        .HasPrecision(8, 2);

    // Distancia en km con 2 decimales: hasta 99.999,99 km
    modelBuilder.Entity<WorkoutSet>()
        .Property(s => s.DistanceKm)
        .HasPrecision(7, 2);

    modelBuilder.Entity<WorkoutSessionRoutine>(entity =>
    {
        // Clave compuesta: una rutina no puede estar dos veces en el mismo entreno
        entity.HasKey(sr => new { sr.WorkoutSessionId, sr.RoutineId });

        entity.HasOne(sr => sr.WorkoutSession)
            .WithMany(s => s.SessionRoutines)
            .HasForeignKey(sr => sr.WorkoutSessionId)
            .OnDelete(DeleteBehavior.Cascade);   // borrar el entreno borra sus vínculos

        entity.HasOne(sr => sr.Routine)
            .WithMany()
            .HasForeignKey(sr => sr.RoutineId)
            .OnDelete(DeleteBehavior.Restrict);  // una rutina usada en entrenos no se puede borrar
    });
}
        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
            configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
        }
}