using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class BodyMetricsTests
{
    [Fact]
    public void Imc_es_peso_entre_altura_al_cuadrado() =>
        Assert.Equal(24.7m, BodyMetrics.Bmi(80, 180));

    [Fact]
    public void Marina_hombre()
    {
        // cintura 85, cuello 38, altura 180 → ≈ 16,1 %
        var fat = BodyMetrics.NavyBodyFat(Sex.Male, 180, 85, 38, null);
        Assert.InRange(fat!.Value, 15.8m, 16.4m);
    }

    [Fact]
    public void Marina_mujer_usa_la_cadera()
    {
        // cintura 70, cadera 95, cuello 32, altura 165 → ≈ 25 %
        var fat = BodyMetrics.NavyBodyFat(Sex.Female, 165, 70, 32, 95);
        Assert.InRange(fat!.Value, 23m, 27m);
        Assert.Null(BodyMetrics.NavyBodyFat(Sex.Female, 165, 70, 32, null));
    }

    [Fact]
    public void Marina_con_medidas_imposibles_no_devuelve_nada() =>
        Assert.Null(BodyMetrics.NavyBodyFat(Sex.Male, 180, 40, 45, null));

    [Fact]
    public void Masa_magra_y_ffmi_normalizado()
    {
        var lean = BodyMetrics.LeanMass(80, 15);
        Assert.Equal(68m, lean);
        // A 1,80 m la corrección es cero; más bajo, suma
        Assert.Equal(21m, BodyMetrics.NormalizedFfmi(lean, 180));
        Assert.Equal(24.1m, BodyMetrics.NormalizedFfmi(lean, 170));
    }

    [Theory]
    [InlineData(Sex.Male, 1780)]
    [InlineData(Sex.Female, 1614)]
    public void Mifflin(Sex sex, int expected) =>
        Assert.Equal(expected, BodyMetrics.RestingKcal(sex, 80, 180, 30));

    [Fact]
    public void Mantenimiento_multiplica_por_la_actividad()
    {
        Assert.Equal(2136, BodyMetrics.MaintenanceKcal(1780, 1));
        Assert.Equal(3382, BodyMetrics.MaintenanceKcal(1780, 5));
    }

    [Fact]
    public void Edad_solo_cumple_al_llegar_el_dia()
    {
        var birth = new DateOnly(2000, 5, 10);
        Assert.Equal(25, BodyMetrics.Age(birth, new DateOnly(2026, 5, 9)));
        Assert.Equal(26, BodyMetrics.Age(birth, new DateOnly(2026, 5, 10)));
    }

    [Fact]
    public void Media_movil_de_7_dias()
    {
        var trend = BodyMetrics.WeightTrend(
        [
            (new DateOnly(2026, 1, 1), 80m),
            (new DateOnly(2026, 1, 7), 82m),
            (new DateOnly(2026, 1, 8), 84m)
        ]);

        Assert.Equal(81m, trend[1].Average7); // 1 y 7 de enero entran
        Assert.Equal(83m, trend[2].Average7); // el día 1 ya queda fuera
    }
}
