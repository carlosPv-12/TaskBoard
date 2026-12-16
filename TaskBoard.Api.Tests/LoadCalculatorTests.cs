using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class LoadCalculatorTests
{
    [Fact]
    public void Barra_o_maquina_cuenta_lo_apuntado() =>
        Assert.Equal(100m, LoadCalculator.EffectiveLoad(LoadMode.External, false, null, 100, null));

    [Theory]
    [InlineData(false, 50)] // dos mancuernas de 25
    [InlineData(true, 25)]  // una mancuerna, por lado
    public void Mancuernas(bool unilateral, int expected) =>
        Assert.Equal(expected, LoadCalculator.EffectiveLoad(LoadMode.PerHand, unilateral, null, 25, null));

    [Fact]
    public void Peso_corporal_con_lastre_y_con_asistencia()
    {
        Assert.Equal(88m, LoadCalculator.EffectiveLoad(LoadMode.Bodyweight, false, 1m, 10, 78));
        Assert.Equal(58m, LoadCalculator.EffectiveLoad(LoadMode.Bodyweight, false, 1m, -20, 78));
        Assert.Equal(52m, LoadCalculator.EffectiveLoad(LoadMode.Bodyweight, false, 0.65m, 0, 80));
        Assert.Equal(0m, LoadCalculator.EffectiveLoad(LoadMode.Bodyweight, false, 1m, -200, 78));
    }

    [Fact]
    public void Sin_peso_corporal_no_hay_carga() =>
        Assert.Null(LoadCalculator.EffectiveLoad(LoadMode.Bodyweight, false, 1m, 10, null));

    [Fact]
    public void Solo_repeticiones_no_tiene_carga_ni_volumen()
    {
        var load = LoadCalculator.EffectiveLoad(LoadMode.RepsOnly, false, null, 20, 80);
        Assert.Null(load);
        Assert.Equal(0m, LoadCalculator.Volume(load, 12, false));
    }

    [Fact]
    public void Por_lado_el_volumen_se_dobla() =>
        Assert.Equal(500m, LoadCalculator.Volume(25, 10, true));

    [Fact]
    public void Peso_del_dia_el_anterior_o_el_primero_posterior()
    {
        var timeline = new BodyWeightTimeline([(new DateOnly(2026, 3, 10), 80m), (new DateOnly(2026, 1, 10), 78m)]);

        Assert.Equal(78m, timeline.On(new DateOnly(2026, 2, 1)));
        Assert.Equal(80m, timeline.On(new DateOnly(2026, 3, 10)));
        Assert.Equal(78m, timeline.On(new DateOnly(2025, 12, 1))); // antes de la primera
        Assert.Null(new BodyWeightTimeline([]).On(new DateOnly(2026, 1, 1)));
    }
}
