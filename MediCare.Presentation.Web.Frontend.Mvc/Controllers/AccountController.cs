
using MediCare.Common.Enum;
using MediCare.Core.Entity.Entity;
using MediCare.Infrastructure.Repository.Context;
using MediCare.Presentation.Web.Frontend.Mvc.Services;
using MediCare.Presentation.Web.Frontend.Mvc.ViewModels.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Presentation.Web.Frontend.Mvc.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;
    private readonly IEmailVerificationService _emailVerification;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext context,
        IEmailVerificationService emailVerification)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _context = context;
        _emailVerification = emailVerification;
    }

    // =========================
    // Patient Registration
    // =========================

    [AllowAnonymous]
    [HttpGet]
    public IActionResult RegisterPatient()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleDashboard();

        return View(new RegisterPatientViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterPatient(
        RegisterPatientViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        // The same email registered before but never verified: nobody has proved
        // they own it, so this attempt takes over that account and a new code goes out.
        var pending = await FindUnconfirmedAsync(model.Email, UserRolesEnum.Patient);

        if (pending != null)
        {
            var refreshed = await RefreshUnconfirmedAsync(
                pending, model.FullName, model.PhoneNumber, model.Password);

            if (!refreshed.Succeeded)
            {
                AddIdentityErrors(refreshed);
                return View(model);
            }

            return await SendRegistrationCodeAndRedirectAsync(pending);
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var user = new ApplicationUser
        {
            FullName = model.FullName.Trim(),
            Email = model.Email.Trim(),
            UserName = model.Email.Trim(),
            PhoneNumber = model.PhoneNumber?.Trim()
        };

        var userResult =
            await _userManager.CreateAsync(user, model.Password);

        if (!userResult.Succeeded)
        {
            await transaction.RollbackAsync();
            AddIdentityErrors(userResult);
            return View(model);
        }

        var roleResult = await _userManager.AddToRoleAsync(
            user,
            UserRolesEnum.Patient.ToString());

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();

            AddIdentityErrors(roleResult);
            return View(model);
        }

        // A walk-in record with the same phone becomes this account's profile,
        // so the patient's history follows them; otherwise a fresh profile.
        // The link only turns active once the email code is verified.
        if (FindMatchingWalkIn(user.PhoneNumber) == null)
        {
            _context.Patients.Add(new Patient
            {
                UserId = user.Id,
                CreationTime = DateTime.UtcNow,
                LastModificationTime = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        var send = await _emailVerification.SendCodeAsync(
            user.Email,
            EmailVerificationService.PurposeRegistration);

        if (!send.Success)
            TempData["VerifyError"] = send.Error;

        return RedirectToAction(nameof(VerifyEmail), new { email = user.Email });
    }

    // =========================
    // Unconfirmed registrations
    // =========================

    /// <summary>An account for this email that never verified its code, in the given role.</summary>
    private async Task<ApplicationUser?> FindUnconfirmedAsync(string? email, UserRolesEnum role)
    {
        if (string.IsNullOrWhiteSpace(email))
            return null;

        var user = await _userManager.FindByEmailAsync(email.Trim());

        if (user == null || user.EmailConfirmed)
            return null;

        return await _userManager.IsInRoleAsync(user, role.ToString()) ? user : null;
    }

    private async Task<IdentityResult> RefreshUnconfirmedAsync(
        ApplicationUser user, string fullName, string? phoneNumber, string password)
    {
        user.FullName = fullName.Trim();
        user.PhoneNumber = phoneNumber?.Trim();

        var update = await _userManager.UpdateAsync(user);

        if (!update.Succeeded)
            return update;

        var remove = await _userManager.RemovePasswordAsync(user);

        if (!remove.Succeeded)
            return remove;

        return await _userManager.AddPasswordAsync(user, password);
    }

    private async Task<IActionResult> SendRegistrationCodeAndRedirectAsync(ApplicationUser user)
    {
        var send = await _emailVerification.SendCodeAsync(
            user.Email!,
            EmailVerificationService.PurposeRegistration);

        if (!send.Success)
            TempData["VerifyError"] = send.Error;

        return RedirectToAction(nameof(VerifyEmail), new { email = user.Email });
    }

    // =========================
    // Doctor Registration
    // =========================

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> RegisterDoctor()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleDashboard();

        var model = new RegisterDoctorViewModel();

        await LoadSpecializationsAsync(model);

        return View(model);
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterDoctor(
        RegisterDoctorViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await LoadSpecializationsAsync(model);
            return View(model);
        }

        var specializationExists =
            await _context.Specializations.AnyAsync(
                s => s.SpecializationId == model.SpecializationId);

        if (!specializationExists)
        {
            ModelState.AddModelError(
                nameof(model.SpecializationId),
                "Please select a valid specialization.");

            await LoadSpecializationsAsync(model);
            return View(model);
        }

        var pendingDoctor = await FindUnconfirmedAsync(model.Email, UserRolesEnum.Doctor);

        if (pendingDoctor != null)
        {
            var refreshed = await RefreshUnconfirmedAsync(
                pendingDoctor, model.FullName, model.PhoneNumber, model.Password);

            if (!refreshed.Succeeded)
            {
                AddIdentityErrors(refreshed);
                await LoadSpecializationsAsync(model);
                return View(model);
            }

            var existingDoctor = await _context.Doctors
                .FirstOrDefaultAsync(d => d.UserId == pendingDoctor.Id);

            if (existingDoctor != null)
            {
                existingDoctor.SpecializationId = model.SpecializationId;
                existingDoctor.EnName = model.FullName.Trim();
                existingDoctor.DoctorDegree = model.DoctorDegree?.Trim();
                existingDoctor.LastModificationTime = DateTime.UtcNow;

                await _context.SaveChangesAsync();
            }

            return await SendRegistrationCodeAndRedirectAsync(pendingDoctor);
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        var user = new ApplicationUser
        {
            FullName = model.FullName.Trim(),
            Email = model.Email.Trim(),
            UserName = model.Email.Trim(),
            PhoneNumber = model.PhoneNumber?.Trim()
        };

        var userResult =
            await _userManager.CreateAsync(user, model.Password);

        if (!userResult.Succeeded)
        {
            await transaction.RollbackAsync();

            AddIdentityErrors(userResult);
            await LoadSpecializationsAsync(model);

            return View(model);
        }

        var roleResult = await _userManager.AddToRoleAsync(
            user,
            UserRolesEnum.Doctor.ToString());

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync();

            AddIdentityErrors(roleResult);
            await LoadSpecializationsAsync(model);

            return View(model);
        }

        var doctor = new Doctor
        {
            UserId = user.Id,
            SpecializationId = model.SpecializationId,

            EnName = model.FullName.Trim(),
            ArName = string.Empty,

            EnDescription = string.Empty,
            ArDescription = string.Empty,

            DoctorDegree = model.DoctorDegree?.Trim(),
            ConsultationFee = 0,

            CreationTime = DateTime.UtcNow,
            LastModificationTime = DateTime.UtcNow
        };

        _context.Doctors.Add(doctor);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        var send = await _emailVerification.SendCodeAsync(
            user.Email,
            EmailVerificationService.PurposeRegistration);

        if (!send.Success)
            TempData["VerifyError"] = send.Error;

        return RedirectToAction(nameof(VerifyEmail), new { email = user.Email });
    }

    // =========================
    // Login
    // =========================

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleDashboard();

        return View(new LoginViewModel
        {
            ReturnUrl = returnUrl
        });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _signInManager.PasswordSignInAsync(
            model.Email,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            var loggedInUser = await _userManager.FindByEmailAsync(model.Email);

            if (loggedInUser != null && !loggedInUser.EmailConfirmed)
            {
                // The password is right but the email was never confirmed:
                // sign back out and send a fresh code when the cooldown allows.
                await _signInManager.SignOutAsync();

                if (!string.IsNullOrWhiteSpace(loggedInUser.Email))
                {
                    await _emailVerification.SendCodeAsync(
                        loggedInUser.Email,
                        EmailVerificationService.PurposeRegistration);
                }

                TempData["VerifyInfo"] =
                    "Confirm your email first. We sent you a verification code.";

                return RedirectToAction(
                    nameof(VerifyEmail),
                    new { email = loggedInUser.Email ?? string.Empty });
            }

            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) &&
                Url.IsLocalUrl(model.ReturnUrl))
            {
                return LocalRedirect(model.ReturnUrl);
            }

            return await RedirectToRoleDashboardAsync(model.Email);
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(
                string.Empty,
                "Your account is temporarily locked. Please try again later.");
        }
        else
        {
            ModelState.AddModelError(
                string.Empty,
                "Invalid email or password.");
        }

        return View(model);
    }

    // =========================
    // Email verification (OTP)
    // =========================

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> VerifyEmail(string? email = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleDashboard();

        if (string.IsNullOrWhiteSpace(email))
            return RedirectToAction(nameof(RegisterPatient));

        var model = new VerifyEmailViewModel
        {
            Email = email.Trim(),
            ResendCooldownSeconds =
                await _emailVerification.GetResendCooldownSecondsAsync(
                    email,
                    EmailVerificationService.PurposeRegistration),
            Info = TempData["VerifyInfo"] as string,
            Error = TempData["VerifyError"] as string
        };

        return View(model);
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyEmail(VerifyEmailViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Email))
            return RedirectToAction(nameof(RegisterPatient));

        model.ResendCooldownSeconds =
            await _emailVerification.GetResendCooldownSecondsAsync(
                model.Email,
                EmailVerificationService.PurposeRegistration);

        var check = await _emailVerification.VerifyCodeAsync(
            model.Email,
            EmailVerificationService.PurposeRegistration,
            model.Code);

        if (!check.Success)
        {
            model.Error = check.Error;
            model.Code = string.Empty;

            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);

        if (user == null)
        {
            model.Error = "This account was not found. Please register again.";

            return View(model);
        }

        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            await _userManager.UpdateAsync(user);
        }

        // The email is now proven, so the account may claim the walk-in
        // record that carries its phone number (first verified account wins).
        var linked = await LinkWalkInRecordAsync(user);

        await _signInManager.SignInAsync(user, isPersistent: false);

        if (linked)
            TempData["ClinicNotice"] =
                "Your email is confirmed, and your previous clinic visits were linked to your account.";

        return RedirectToRoleDashboard();
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendVerificationCode(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return RedirectToAction(nameof(RegisterPatient));

        var send = await _emailVerification.SendCodeAsync(
            email,
            EmailVerificationService.PurposeRegistration);

        if (send.Success)
            TempData["VerifyInfo"] = "A new code was sent to your email.";
        else
            TempData["VerifyError"] = send.Error;

        return RedirectToAction(nameof(VerifyEmail), new { email });
    }

    // =========================
    // Password reset (OTP)
    // =========================

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleDashboard();

        return View(new ForgotPasswordViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var email = EmailVerificationService.NormalizeEmail(model.Email);

        // The answer is always the same, so the form cannot be used to find
        // out which emails have an account.
        var user = await _userManager.FindByEmailAsync(email);

        if (user != null)
            await _emailVerification.SendCodeAsync(
                email,
                EmailVerificationService.PurposePasswordReset);

        return RedirectToAction(nameof(ResetPassword), new { email });
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ResetPassword(string? email = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToRoleDashboard();

        if (string.IsNullOrWhiteSpace(email))
            return RedirectToAction(nameof(ForgotPassword));

        var model = new ResetPasswordViewModel
        {
            Email = email.Trim(),
            ResendCooldownSeconds =
                await _emailVerification.GetResendCooldownSecondsAsync(
                    email,
                    EmailVerificationService.PurposePasswordReset),
            Info = TempData["ResetInfo"] as string,
            Error = TempData["ResetError"] as string
        };

        return View(model);
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var email = EmailVerificationService.NormalizeEmail(model.Email);

        var check = await _emailVerification.VerifyCodeAsync(
            email,
            EmailVerificationService.PurposePasswordReset,
            model.Code);

        if (!check.Success)
        {
            ModelState.AddModelError(string.Empty, check.Error ?? "The code is not correct.");
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(email);

        if (user == null)
        {
            // Should not happen (codes only go out for real accounts), but keep
            // the answer identical either way.
            TempData["ResetInfo"] = "If an account exists for this email, its password was reset.";
            return RedirectToAction(nameof(Login));
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        var reset = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);

        if (!reset.Succeeded)
        {
            foreach (var error in reset.Errors)
                ModelState.AddModelError(string.Empty, error.Description);

            return View(model);
        }

        // Entering the emailed code proves the inbox, so an unconfirmed
        // account counts as confirmed from here.
        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            await _userManager.UpdateAsync(user);
        }

        TempData["ResetInfo"] = "Your password was reset. Sign in with the new one.";

        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendPasswordResetCode(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return RedirectToAction(nameof(ForgotPassword));

        var send = await _emailVerification.SendCodeAsync(
            email,
            EmailVerificationService.PurposePasswordReset);

        if (send.Success)
            TempData["ResetInfo"] = "A new code was sent to your email.";
        else
            TempData["ResetError"] = send.Error;

        return RedirectToAction(nameof(ResetPassword), new { email });
    }

    /// <summary>Finds a walk-in patient row (no account yet) whose phone matches,
    /// comparing digits only so spacing and formats do not matter.</summary>
    private Patient? FindMatchingWalkIn(string? phoneNumber)
    {
        var digits = OnlyDigits(phoneNumber);

        if (digits.Length < 6)
            return null;

        return _context.Patients
            .AsEnumerable()
            .Where(patient => patient.UserId == null)
            .FirstOrDefault(patient => OnlyDigits(patient.PhoneNumber) == digits);
    }

    /// <summary>Claims the matching walk-in row for a freshly verified account.
    /// Returns true when an existing record was linked.</summary>
    private async Task<bool> LinkWalkInRecordAsync(ApplicationUser user)
    {
        var walkIn = FindMatchingWalkIn(user.PhoneNumber);

        if (walkIn != null)
        {
            walkIn.UserId = user.Id;
            walkIn.LastModificationTime = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return true;
        }

        // No walk-in matched: make sure the account still has a profile row,
        // in case it was held back for a link that never happened.
        var hasProfile = await _context.Patients
            .AnyAsync(patient => patient.UserId == user.Id);

        if (!hasProfile && (await _userManager.GetRolesAsync(user))
                .Contains(UserRolesEnum.Patient.ToString()))
        {
            _context.Patients.Add(new Patient
            {
                UserId = user.Id,
                CreationTime = DateTime.UtcNow,
                LastModificationTime = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
        }

        return false;
    }

    private static string OnlyDigits(string? value)
        => new string((value ?? string.Empty).Where(char.IsDigit).ToArray());

    // =========================
    // Logout
    // =========================

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();

        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    // =========================
    // Helpers
    // =========================

    private async Task LoadSpecializationsAsync(
        RegisterDoctorViewModel model)
    {
        model.Specializations = await _context.Specializations
            .AsNoTracking()
            .OrderBy(s => s.EnName)
            .Select(s => new SelectListItem
            {
                Value = s.SpecializationId.ToString(),
                Text = s.EnName
            })
            .ToListAsync();
    }

    private void AddIdentityErrors(
        IdentityResult result)
    {
        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(
                string.Empty,
                error.Description);
        }
    }

    private IActionResult RedirectToRoleDashboard()
    {
        if (User.IsInRole(UserRolesEnum.SuperAdmin.ToString()))
            return RedirectToAction("Index", "Dashboard",
                new { area = "SuperAdmin" });

        if (User.IsInRole(UserRolesEnum.ClinicAdmin.ToString()))
            return RedirectToAction("Index", "Dashboard",
                new { area = "Admin" });

        if (User.IsInRole(UserRolesEnum.Doctor.ToString()))
            return RedirectToAction("Index", "Dashboard",
                new { area = "Doctor" });

        if (User.IsInRole(UserRolesEnum.Patient.ToString()))
            return RedirectToAction("Index", "Dashboard",
                new { area = "Patient" });

        return RedirectToAction(nameof(AccessDenied));
    }

    private async Task<IActionResult> RedirectToRoleDashboardAsync(
        string email)
    {
        var user = await _userManager.FindByEmailAsync(email);

        if (user is null)
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction(nameof(AccessDenied));
        }

        var roles = await _userManager.GetRolesAsync(user);

        if (roles.Contains(UserRolesEnum.SuperAdmin.ToString()))
            return RedirectToAction("Index", "Dashboard",
                new { area = "SuperAdmin" });

        if (roles.Contains(UserRolesEnum.ClinicAdmin.ToString()))
            return RedirectToAction("Index", "Dashboard",
                new { area = "Admin" });

        if (roles.Contains(UserRolesEnum.Doctor.ToString()))
            return RedirectToAction("Index", "Dashboard",
                new { area = "Doctor" });

        if (roles.Contains(UserRolesEnum.Patient.ToString()))
            return RedirectToAction("Index", "Dashboard",
                new { area = "Patient" });

        await _signInManager.SignOutAsync();

        return RedirectToAction(nameof(AccessDenied));
    }
}
