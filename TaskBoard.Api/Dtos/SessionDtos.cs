namespace TaskBoard.Api.Dtos;

/// <summary>LastSeen = última renovación. Las fechas van en UTC.</summary>
public record SessionDeviceDto(int Id, string Name, string? Device, DateTime LastSeen, bool Current);

public record SecurityEventDto(DateTime At, string Type, string? Device, string? Ip);

public record SessionsDto(List<SessionDeviceDto> Devices, List<SecurityEventDto> Events);
