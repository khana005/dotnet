using System.Security.Claims;
using ConsumerComplaint.Application.DTOs;
using ConsumerComplaint.Application.Interfaces;
using ConsumerComplaint.Domain.Enums;
using ConsumerComplaint.Domain.Exceptions;
using ConsumerComplaint.Infrastructure.Identity;
using ConsumerComplaint.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ConsumerComplaint.Web.Controllers;

public class AccountController : Controller
{
    private readonly IAuthService _authService;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountController(
        IAuthService authService,
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager)
    {
        _authService = authService;
        _signInManager = signInManager;
        _userManager = userManager;
    }

    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View(new LoginRequestDto());
    }

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Login(LoginRequestDto model, string? returnUrl = null, CancellationToken ct = default)
    {
        ViewData["ReturnUrl"] = returnUrl;
        if (!ModelState.IsValid)
            return View(model);

        try
        {
            var auth = await _authService.LoginAsync(model, ct);
            var user = await _userManager.FindByIdAsync(auth.UserId);
            if (user is null)
                throw new InvalidOperationException("The authenticated account could not be loaded.");

            await _signInManager.SignInAsync(user, model.RememberMe);
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);

            return RedirectToRoleHome(auth.Roles);
        }
        catch (UnauthorizedDomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [AllowAnonymous]
    public IActionResult Register() => View(new RegisterRequestDto());

    [HttpPost]
    [AllowAnonymous]
    public async Task<IActionResult> Register(RegisterRequestDto model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        try
        {
            var auth = await _authService.RegisterConsumerAsync(model, ct);
            var user = await _userManager.FindByIdAsync(auth.UserId);
            if (user is null)
                throw new InvalidOperationException("The registered account could not be loaded.");

            await _signInManager.SignInAsync(user, isPersistent: false);
            return RedirectToAction("Index", "Complaints");
        }
        catch (DomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    [Authorize(Roles = UserRoles.Consumer)]
    [HttpGet]
    public async Task<IActionResult> Profile(CancellationToken ct)
    {
        var profile = await _authService.GetConsumerProfileAsync(CurrentUserId, ct);
        return View(new ProfileEditViewModel
        {
            FullName = profile.FullName,
            Email = profile.Email,
            PhoneNumber = profile.PhoneNumber,
            AddressLine = profile.AddressLine,
            City = profile.City,
            State = profile.State,
            PostalCode = profile.PostalCode,
            PreferredLanguage = profile.PreferredLanguage
        });
    }

    [Authorize(Roles = UserRoles.Consumer)]
    [HttpPost]
    public async Task<IActionResult> Profile(ProfileEditViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
            return View(model);

        await _authService.UpdateConsumerProfileAsync(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty, model, ct);
        TempData["Success"] = "Your profile was updated.";
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    private IActionResult RedirectToRoleHome(IReadOnlyList<string> roles)
    {
        if (roles.Contains(UserRoles.Admin))
            return RedirectToAction("Index", "Admin");
        if (roles.Contains(UserRoles.CompanyRepresentative))
            return RedirectToAction("Index", "Company");
        if (roles.Contains(UserRoles.Consumer))
            return RedirectToAction("Index", "Complaints");

        return RedirectToAction("Index", "Home");
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
}
