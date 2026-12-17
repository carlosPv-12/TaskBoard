using Microsoft.AspNetCore.Mvc;
using TaskBoard.Api.Controllers;
using TaskBoard.Api.Dtos;
using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class BodyTests
{
    private static readonly DateOnly Day = new(2026, 3, 1);

    [Fact]
    public void Resumen_vacio_sin_mediciones()
    {
        var summary = BodySummaryBuilder.Build(null, [], Day);
        Assert.Null(summary.WeightKg);
        Assert.Empty(summary.WeightTrend);
    }

    [Fact]
    public void La_bascula_manda_sobre_la_marina_y_el_cambio_es_a_30_dias()
    {
        var profile = new UserProfile { Sex = Sex.Male, HeightCm = 180 };
        var summary = BodySummaryBuilder.Build(profile,
        [
            new BodyMeasurement { Date = Day.AddDays(-40), WeightKg = 78 },
            new BodyMeasurement { Date = Day.AddDays(-10), WeightKg = 79 },
            new BodyMeasurement { Date = Day, WeightKg = 80, WaistCm = 85, NeckCm = 38, BodyFatPct = 12 }
        ], Day);

        Assert.Equal(12m, summary.BodyFatPct);
        Assert.Equal(BodyFatSource.Scale, summary.BodyFatSource);
        Assert.Equal(2m, summary.WeightChangeKg);
        Assert.Equal(Day.AddDays(-40), summary.WeightChangeSince);
    }

    [Fact]
    public async Task Apuntar_dos_veces_el_mismo_dia_sustituye_la_fila()
    {
        using var db = new TestDb();
        var api = db.Controller(c => new BodyController(c, TestDb.Clock));

        await api.SaveMeasurement(new SaveBodyMeasurementDto { Date = Day, WeightKg = 80 });
        await api.SaveMeasurement(new SaveBodyMeasurementDto { Date = Day, WeightKg = 81 });

        using var context = db.Context();
        Assert.Equal(81m, Assert.Single(context.BodyMeasurements).WeightKg);
    }

    [Fact]
    public async Task No_se_puede_tocar_la_medicion_de_otro_usuario()
    {
        using var db = new TestDb();
        await db.Controller(c => new BodyController(c, TestDb.Clock))
            .SaveMeasurement(new SaveBodyMeasurementDto { Date = Day, WeightKg = 80 });

        int id;
        using (var context = db.Context()) id = context.BodyMeasurements.Single().Id;

        var other = db.Controller(c => new BodyController(c, TestDb.Clock), TestDb.Other);

        Assert.IsType<NotFoundResult>(await other.DeleteMeasurement(id));
        var update = await other.UpdateMeasurement(id, new SaveBodyMeasurementDto { Date = Day, WeightKg = 90 });
        Assert.IsType<NotFoundResult>(update.Result);
        var list = Assert.IsType<OkObjectResult>((await other.GetMeasurements()).Result);
        Assert.Empty((IEnumerable<BodyMeasurementDto>)list.Value!);
    }
}
