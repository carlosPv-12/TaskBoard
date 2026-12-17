namespace TaskBoard.Api.Services;

/// <summary>Los datos no cumplen una regla. El mensaje está escrito para enseñárselo a quien llama.</summary>
public class RuleException(string message) : Exception(message);
