using System.ComponentModel.DataAnnotations;

namespace TaskBoard.Api.Dtos;

/// <summary>Objetivo de un ejercicio dentro de la rutina (todo opcional).</summary>
public class RoutineExerciseTargetDto
{
    [Range(1, 20)] public int? TargetSets { get; set; }
    [Range(1, 100)] public int? TargetRepsMin { get; set; }
    [Range(1, 100)] public int? TargetRepsMax { get; set; }
    [Range(0, 10)] public int? TargetRir { get; set; }
    [Range(5, 3600)] public int? TargetSeconds { get; set; }
    [Range(0, 900)] public int? RestSeconds { get; set; }
    [MaxLength(300)] public string? Notes { get; set; }
    [Range(1, 20)] public int? SupersetGroup { get; set; }
}
