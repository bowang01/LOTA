using System.ComponentModel.DataAnnotations;
using LOTA.Model;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LOTAWeb.Controllers.Api;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IAntiforgery antiforgery) : ControllerBase
{
    [HttpGet("csrf")]
    [AllowAnonymous]
    public IActionResult Csrf()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new { token = antiforgery.GetAndStoreTokens(HttpContext).RequestToken });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await userManager.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive)
            return Unauthorized(new { message = "Invalid email or password." });

        var result = await signInManager.PasswordSignInAsync(user, request.Password, request.RememberMe, lockoutOnFailure: false);
        if (result.RequiresTwoFactor)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Two-factor authentication is not yet available in this client. Please use the existing portal." });
        if (result.IsLockedOut)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "This account is locked." });
        if (!result.Succeeded)
            return Unauthorized(new { message = "Invalid email or password." });

        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me()
    {
        Response.Headers.CacheControl = "no-store";
        var user = await userManager.GetUserAsync(User);
        if (user is null || !user.IsActive)
            return Unauthorized();
        var roles = await userManager.GetRolesAsync(user);
        var displayName = string.IsNullOrWhiteSpace(user.FirstName) ? user.LastName : user.FirstName;
        var hasPassword = await userManager.HasPasswordAsync(user);
        return Ok(new { hasPassword, userId = user.Id, userName = user.UserName, displayName, mustChangePassword = user.MustChangePassword, roles });
    }

    [HttpPost("change-password")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null || !user.IsActive)
            return Unauthorized();
        if (request.CurrentPassword == request.NewPassword)
            return BadRequest(new { message = "Choose a password different from your current password." });

        // Identity saves the tracked account together with the new hash and security stamp.
        var required = user.MustChangePassword;
        user.MustChangePassword = false;
        var result = await userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            user.MustChangePassword = required;
            return BadRequest(new { message = string.Join(" ", result.Errors.Select(error => error.Description)) });
        }
        if (required)
            await signInManager.RefreshSignInAsync(user);
        else
            await signInManager.SignOutAsync();
        return NoContent();
    }

    [HttpPost("logout")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        return NoContent();
    }
}

public sealed record LoginRequest([Required, EmailAddress] string Email, [Required] string Password, bool RememberMe);
public sealed record ChangePasswordRequest([Required] string CurrentPassword, [Required, StringLength(100, MinimumLength = 6)] string NewPassword);
