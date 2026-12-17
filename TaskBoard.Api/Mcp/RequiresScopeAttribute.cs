namespace TaskBoard.Api.Mcp;

/// <summary>Permiso que necesita el token para usar una herramienta. Toda herramienta debe tenerlo.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequiresScopeAttribute(string scope) : Attribute
{
    public string Scope { get; } = scope;
}
