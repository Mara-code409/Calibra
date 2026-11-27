using System.ComponentModel.DataAnnotations;

namespace Calibra.Api.Dtos;

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record UserDto(Guid Id, string Email, string FullName, string Role, bool IsActive, IReadOnlyList<TeamRefDto> Teams);

public record TeamRefDto(Guid Id, string Name);

public record LoginResponse(string Token, DateTime ExpiresAt, UserDto User);

public record CreateUserRequest(
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MaxLength(120)] string FullName,
    [Required, MinLength(8)] string Password,
    [Required] string Role,
    Guid? TeamId);

public record UpdateUserRequest(
    [Required, MaxLength(120)] string FullName,
    [Required] string Role);

public record CreateTeamRequest([Required, MaxLength(80)] string Name);

public record AddMemberRequest([Required] Guid UserId);

public record TeamDto(Guid Id, string Name, IReadOnlyList<TeamMemberDto> Members);

public record TeamMemberDto(Guid UserId, string FullName, string Email, string Role);

public record AuditDto(long Id, Guid? ActorId, string ObjectType, string ObjectId, string Action, string? BeforeJson, string? AfterJson, DateTime OccurredAt);
