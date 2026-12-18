using System.ComponentModel.DataAnnotations;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Dtos;

public class SetExerciseStatusDto
{
    [EnumDataType(typeof(ExerciseStatus))]
    public ExerciseStatus Status { get; set; }
}
