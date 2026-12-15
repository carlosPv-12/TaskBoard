using TaskBoard.Api.Models;
using TaskBoard.Api.Services;

namespace TaskBoard.Api.Tests;

public class ProgressionAdvisorTests
{
    private static Exercise Bench(string group = "Pecho", LoadMode mode = LoadMode.External) =>
        new() { Name = "x", MuscleGroup = group, LoadMode = mode };

    [Fact]
    public void Todas_las_series_en_el_maximo_sube_el_peso_y_vuelve_al_minimo()
    {
        var s = ProgressionAdvisor.Suggest(Bench(), 3, 4, 6, [(60, 6), (60, 6), (60, 6)])!;
        Assert.Equal(62.5m, s.Weight);
        Assert.Equal(4, s.Reps);
    }

    [Fact]
    public void En_pierna_sube_5_kg() =>
        Assert.Equal(105m, ProgressionAdvisor.Suggest(Bench("Piernas"), 2, 6, 8, [(100, 8), (100, 8)])!.Weight);

    [Fact]
    public void Si_falta_una_serie_o_repeticiones_mantiene_el_peso_y_pide_una_mas()
    {
        var s = ProgressionAdvisor.Suggest(Bench(), 3, 4, 6, [(60, 6), (60, 5), (60, 4)])!;
        Assert.Equal(60m, s.Weight);
        Assert.Equal(5, s.Reps);

        // Menos series de las objetivo: no cuenta como completado
        Assert.Equal(60m, ProgressionAdvisor.Suggest(Bench(), 3, 4, 6, [(60, 6), (60, 6)])!.Weight);
    }

    [Fact]
    public void El_calentamiento_no_cuenta()
    {
        var s = ProgressionAdvisor.Suggest(Bench(), 2, 4, 6, [(20, 12), (60, 6), (60, 6)])!;
        Assert.Equal(62.5m, s.Weight);
    }

    [Fact]
    public void Solo_repeticiones_y_sin_historial()
    {
        var s = ProgressionAdvisor.Suggest(Bench(mode: LoadMode.RepsOnly), 3, 8, 12, [(null, 10), (null, 9)])!;
        Assert.Null(s.Weight);
        Assert.Equal(10, s.Reps);
        Assert.Null(ProgressionAdvisor.Suggest(Bench(), 3, 4, 6, []));
    }
}
