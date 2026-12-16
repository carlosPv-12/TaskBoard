using System.Globalization;
using System.Text;
using TaskBoard.Api.Models;

namespace TaskBoard.Api.Services;

public record ExerciseClassification(
    LoadMode LoadMode, decimal? BodyweightFactor, bool IsUnilateral, List<string> SecondaryMuscleGroups);

/// <summary>Propone cómo se carga un ejercicio a partir de su nombre. El usuario lo revisa antes de aplicar.</summary>
public static class ExerciseClassifier
{
    /// <summary>Minúsculas y sin tildes: el mismo criterio que normalize-text.ts.</summary>
    public static string Normalize(string value)
    {
        var builder = new StringBuilder();
        foreach (var c in value.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c);
        }

        return builder.ToString().ToLowerInvariant().Trim();
    }

    /// <summary>Null si ninguna regla cambia nada respecto a "carga externa, bilateral, sin secundarios".</summary>
    public static ExerciseClassification? Classify(string name, string muscleGroup, ExerciseType type)
    {
        var n = Normalize(name);

        if (type == ExerciseType.Time)
        {
            return n.Contains("plancha") && n.Contains("lateral")
                ? new ExerciseClassification(LoadMode.External, null, true, [])
                : null;
        }

        var (mode, factor, unilateral) = Load(n);
        var secondary = Secondary(n)
            // El músculo principal no puede ser a la vez secundario
            .Where(group => Normalize(group).TrimEnd('s') != Normalize(muscleGroup).TrimEnd('s'))
            .ToList();

        return mode == LoadMode.External && !unilateral && secondary.Count == 0
            ? null
            : new ExerciseClassification(mode, factor, unilateral, secondary);
    }

    // El orden importa: las reglas más concretas van primero
    private static (LoadMode Mode, decimal? Factor, bool Unilateral) Load(string n)
    {
        if (n.Contains("remo invertido")) return (LoadMode.Bodyweight, 0.60m, false);
        if (n.Contains("remo con mancuerna") || n.Contains("bulgara")) return (LoadMode.PerHand, null, true);
        if (n.Contains("pallof")) return (LoadMode.RepsOnly, null, true);
        if (Has(n, "rueda abdominal", "elevaciones de piernas", "dead bug")) return (LoadMode.RepsOnly, null, false);
        if (n.Contains("mancuerna")) return (LoadMode.PerHand, null, false);
        if (Has(n, "curl martillo", "elevaciones laterales", "pajaros") && !Has(n, "polea", "maquina"))
            return (LoadMode.PerHand, null, false);
        if (n.Contains("dominada")) return (LoadMode.Bodyweight, 1.00m, false);
        if (n.Contains("fondos")) return (LoadMode.Bodyweight, 0.95m, false);

        if (IsPushUp(n))
        {
            if (n.Contains("rodillas")) return (LoadMode.Bodyweight, 0.50m, false);
            if (n.Contains("declinad") || (n.Contains("pies") && n.Contains("elevad")))
                return (LoadMode.Bodyweight, 0.70m, false);
            return (LoadMode.Bodyweight, 0.65m, false);
        }

        return (LoadMode.External, null, false);
    }

    // "Flexión de muñeca" o "flexión de rodilla en máquina" no son flexiones en el suelo
    private static bool IsPushUp(string n) =>
        n.Contains("flexion") &&
        !Has(n, "muneca", "cadera", "tronco", "plantar", "femoral", "isquio", "maquina", "de rodilla ");

    private static string[] Secondary(string n)
    {
        if (n.Contains("dominada")) return ["Bíceps"];
        if (n.Contains("fondos")) return ["Tríceps", "Hombros"];
        if (n.Contains("press militar")) return ["Tríceps"];
        if (Has(n, "press banca", "press inclinado") || IsPushUp(n)) return ["Tríceps", "Hombros"];
        if (Has(n, "bulgara", "sentadilla", "prensa")) return ["Glúteos"];
        if (Has(n, "peso muerto rumano", "hip thrust")) return ["Isquios", "Glúteos"];
        if (Has(n, "remo", "jalon")) return ["Bíceps"];
        return [];
    }

    private static bool Has(string name, params string[] fragments) => fragments.Any(name.Contains);
}
