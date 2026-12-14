using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class ExerciseClassifierTests
{
    [Theory]
    [InlineData("Dominadas supinas", LoadMode.Bodyweight, 1.00, false)]
    [InlineData("Fondos en paralelas", LoadMode.Bodyweight, 0.95, false)]
    [InlineData("Flexiones", LoadMode.Bodyweight, 0.65, false)]
    [InlineData("Flexiones de rodillas", LoadMode.Bodyweight, 0.50, false)]
    [InlineData("Flexiones con pies elevados", LoadMode.Bodyweight, 0.70, false)]
    [InlineData("Remo invertido", LoadMode.Bodyweight, 0.60, false)]
    [InlineData("Remo con mancuerna", LoadMode.PerHand, null, true)]
    [InlineData("Sentadilla búlgara", LoadMode.PerHand, null, true)]
    [InlineData("Press inclinado con mancuernas", LoadMode.PerHand, null, false)]
    [InlineData("Pájaros", LoadMode.PerHand, null, false)]
    [InlineData("Press Pallof", LoadMode.RepsOnly, null, true)]
    [InlineData("Elevaciones de piernas", LoadMode.RepsOnly, null, false)]
    [InlineData("Press banca", LoadMode.External, null, false)]
    public void Clasifica_por_el_nombre(string name, LoadMode mode, double? factor, bool unilateral)
    {
        var result = ExerciseClassifier.Classify(name, "Pecho", ExerciseType.Strength)!;

        Assert.Equal(mode, result.LoadMode);
        Assert.Equal((decimal?)factor, result.BodyweightFactor);
        Assert.Equal(unilateral, result.IsUnilateral);
    }

    [Fact]
    public void El_musculo_principal_no_se_repite_como_secundario() =>
        Assert.Equal(["Isquios"],
            ExerciseClassifier.Classify("Hip thrust", "Glúteos", ExerciseType.Strength)!.SecondaryMuscleGroups);

    [Theory]
    [InlineData("Curl de bíceps en polea")]
    [InlineData("Flexión de muñeca")]
    public void Lo_que_no_encaja_no_cambia(string name) =>
        Assert.Null(ExerciseClassifier.Classify(name, "Bíceps", ExerciseType.Strength));

    [Fact]
    public async Task La_vista_previa_no_guarda_y_aplicar_no_toca_lo_ya_revisado_ni_lo_ajeno()
    {
        using var db = new TestDb();
        using (var seed = db.Context())
        {
            seed.Exercises.AddRange(
                new Exercise { Name = "Dominadas", MuscleGroup = "Espalda", UserId = TestDb.Me },
                new Exercise { Name = "Fondos", MuscleGroup = "Pecho", UserId = TestDb.Me, LoadConfigured = true },
                new Exercise { Name = "Flexiones", MuscleGroup = "Pecho", UserId = TestDb.Other });
            seed.SaveChanges();
        }

        var preview = await db.Controller(c => new ExercisesController(c)).AutoClassify(dryRun: true);

        var ok = Assert.IsType<OkObjectResult>(preview.Result);
        Assert.Single((List<ExerciseClassificationDto>)ok.Value!);
        using (var context = db.Context())
        {
            Assert.All(context.Exercises, e => Assert.Equal(LoadMode.External, e.LoadMode));
        }

        await db.Controller(c => new ExercisesController(c)).AutoClassify(dryRun: false);

        using var after = db.Context();
        Assert.Equal(LoadMode.Bodyweight, after.Exercises.Single(e => e.Name == "Dominadas").LoadMode);
        Assert.Equal(LoadMode.External, after.Exercises.Single(e => e.Name == "Fondos").LoadMode);
        Assert.Equal(LoadMode.External, after.Exercises.Single(e => e.Name == "Flexiones").LoadMode);
    }
}
