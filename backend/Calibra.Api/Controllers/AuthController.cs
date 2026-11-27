using System.Security.Claims;
using Calibra.Api.Domain;
using Calibra.Api.Dtos;
using Calibra.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Calibra.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private const string InvalidLogin = "Email sau parolă incorectă.";

    private readonly UserManager<AppUser> _users;
    private readonly TokenService _tokens;
    private readonly UserMapper _mapper;

    public AuthController(UserManager<AppUser> users, TokenService tokens, UserMapper mapper)
    {
        _users = users;
        _tokens = tokens;
        _mapper = mapper;
    }

    /// <summary>Autentificare cu email și parolă (SA1, E01).</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req)
    {
        var user = await _users.FindByEmailAsync(req.Email);
        // Același mesaj pentru email inexistent, parolă greșită sau cont dezactivat,
        // ca să nu se poată afla ce conturi există.
        if (user is null || !user.IsActive || !await _users.CheckPasswordAsync(user, req.Password))
            return Unauthorized(new ProblemDetails { Title = InvalidLogin, Status = 401 });

        var dto = await _mapper.ToDto(user);
        var (token, expires) = _tokens.Create(user, dto.Role);
        return new LoginResponse(token, expires, dto);
    }

    /// <summary>Utilizatorul curent, după token.</summary>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserDto>> Me()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = id is null ? null : await _users.FindByIdAsync(id);
        if (user is null || !user.IsActive) return Unauthorized();
        return await _mapper.ToDto(user);
    }
}
