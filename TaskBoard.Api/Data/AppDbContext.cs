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
    public DbSet<UserProfile> UserProfiles { get; set; }
    public DbSet<BodyMeasurement> BodyMeasurements { get; set; }
    public DbSet<ApiToken> ApiTokens { get; set; }
    public DbSet<ApiAuditLog> ApiAuditLogs { get; set; }

   protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<RefreshToken>(entity =>
    {
        entity.Property(r => r.TokenHash).HasMaxLength(64); // SHA-256 en hexadecimal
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