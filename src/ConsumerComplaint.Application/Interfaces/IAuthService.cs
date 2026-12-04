using ConsumerComplaint.Application.DTOs;

namespace ConsumerComplaint.Application.Interfaces;

public interface IAuthService
{
    Task<AuthResponseDto> RegisterConsumerAsync(RegisterRequestDto dto, CancellationToken ct = default);
    Task<AuthResponseDto> LoginAsync(LoginRequestDto dto, CancellationToken ct = default);
    Task<ConsumerProfileDto> GetConsumerProfileAsync(string userId, CancellationToken ct = default);
    Task<ConsumerProfileDto> UpdateConsumerProfileAsync(string userId, UpdateConsumerProfileDto dto, CancellationToken ct = default);
}
