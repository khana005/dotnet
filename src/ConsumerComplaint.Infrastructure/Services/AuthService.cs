using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Entities;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using ConsumerComplaint.Infrastructure.Identity;
using ConsumerComplaint.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace ConsumerComplaint.Infrastructure.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ApplicationDbContext _db;
    private readonly IConfiguration _config;
    private readonly IAuditService _audit;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ApplicationDbContext db,
        IConfiguration config,
        IAuditService audit)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _db = db;
        _config = config;
        _audit = audit;
    }

    public async Task<AuthResponseDto> RegisterConsumerAsync(RegisterRequestDto dto, CancellationToken ct = default)
    {
        var existing = await _userManager.FindByEmailAsync(dto.Email.Trim());
        if (existing is not null)
            throw new DomainException("An account with this email address already exists.");

        var user = new ApplicationUser
        {
            UserName = dto.Email.Trim(),
            Email = dto.Email.Trim(),
            FullName = dto.FullName.Trim(),
            PhoneNumber = dto.PhoneNumber?.Trim(),
            EmailConfirmed = true
        };

        var result = await _userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded)
            throw new DomainException(string.Join(" ", result.Errors.Select(e => e.Description)));

        await _userManager.AddToRoleAsync(user, UserRoles.Consumer);

        var profile = new ConsumerProfile
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email!,
            PhoneNumber = dto.PhoneNumber?.Trim(),
            City = dto.City?.Trim(),
            State = dto.State?.Trim()
        };
        _db.ConsumerProfiles.Add(profile);
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(user.Id, user.Email, UserRoles.Consumer, "UserRegistered", "ApplicationUser", user.Id, "New consumer account registered.", ct: ct);

        return await BuildAuthResponseAsync(user, [UserRoles.Consumer]);
    }

    public async Task<AuthResponseDto> LoginAsync(LoginRequestDto dto, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email.Trim())
            ?? throw new UnauthorizedDomainException("Invalid email or password.");

        if (user.IsSuspended)
            throw new UnauthorizedDomainException("This account has been suspended by an administrator.");

        var check = await _signInManager.CheckPasswordSignInAsync(user, dto.Password, lockoutOnFailure: true);
        if (check.IsLockedOut)
            throw new UnauthorizedDomainException("Account temporarily locked due to multiple failed login attempts.");
        if (!check.Succeeded)
            throw new UnauthorizedDomainException("Invalid email or password.");

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        await _audit.LogAsync(user.Id, user.Email, roles.FirstOrDefault(), "UserLoggedInApi", "ApplicationUser", user.Id, "Authenticated via API.", ct: ct);

        return await BuildAuthResponseAsync(user, roles);
    }

    public async Task<ConsumerProfileDto> GetConsumerProfileAsync(string userId, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId) ?? throw new NotFoundException("User", userId);
        var profile = await _db.ConsumerProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);

        return new ConsumerProfileDto
        {
            UserId = userId,
            FullName = profile?.FullName ?? user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = profile?.PhoneNumber ?? user.PhoneNumber,
            AddressLine = profile?.AddressLine,
            City = profile?.City,
            State = profile?.State,
            PostalCode = profile?.PostalCode,
            PreferredLanguage = user.PreferredLanguage
        };
    }

    public async Task<ConsumerProfileDto> UpdateConsumerProfileAsync(string userId, UpdateConsumerProfileDto dto, CancellationToken ct = default)
    {
        var user = await _userManager.FindByIdAsync(userId) ?? throw new NotFoundException("User", userId);
        user.FullName = dto.FullName.Trim();
        user.PhoneNumber = dto.PhoneNumber?.Trim();
        user.PreferredLanguage = string.IsNullOrWhiteSpace(dto.PreferredLanguage) ? "en" : dto.PreferredLanguage.Trim();
        await _userManager.UpdateAsync(user);

        var profile = await _db.ConsumerProfiles.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (profile is null)
        {
            profile = new ConsumerProfile { UserId = userId, Email = user.Email ?? string.Empty };
            _db.ConsumerProfiles.Add(profile);
        }

        profile.FullName = dto.FullName.Trim();
        profile.PhoneNumber = dto.PhoneNumber?.Trim();
        profile.AddressLine = dto.AddressLine?.Trim();
        profile.City = dto.City?.Trim();
        profile.State = dto.State?.Trim();
        profile.PostalCode = dto.PostalCode?.Trim();
        await _db.SaveChangesAsync(ct);

        await _audit.LogAsync(userId, user.Email, UserRoles.Consumer, "ProfileUpdated", nameof(ConsumerProfile), profile.Id.ToString(), "Consumer updated profile details.", ct: ct);
        return await GetConsumerProfileAsync(userId, ct);
    }

    private Task<AuthResponseDto> BuildAuthResponseAsync(ApplicationUser user, IReadOnlyList<string> roles)
    {
        var signingKey = _config["JwtSettings:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
            throw new InvalidOperationException("JwtSettings:SigningKey must be configured (at least 32 characters) via environment variables or user-secrets.");

        var issuer = _config["JwtSettings:Issuer"] ?? "ConsumerComplaintPortal";
        var audience = _config["JwtSettings:Audience"] ?? "ConsumerComplaintPortalClients";
        var expiryMinutes = _config.GetValue("JwtSettings:ExpiryMinutes", 120);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        foreach (var role in roles)
            claims.Add(new Claim(ClaimTypes.Role, role));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var expires = DateTime.UtcNow.AddMinutes(expiryMinutes);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds);

        return Task.FromResult(new AuthResponseDto
        {
            Token = new JwtSecurityTokenHandler().WriteToken(token),
            ExpiresAtUtc = expires,
            UserId = user.Id,
            Email = user.Email ?? string.Empty,
            FullName = user.FullName,
            Roles = roles
        });
    }
}
