using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Encodings.Web;
using WebApp.Data;
using WebApp.Models;
using WebApp.Services;
using WebApp.ViewModel;

namespace WebApp.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IEncryptionService _encryptionService;
        private readonly IEmailService _emailService;
        private readonly IWebHostEnvironment _environment;
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly IAuditService _auditService;
        private readonly IReCaptchaService _reCaptchaService;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IEncryptionService encryptionService,
            IEmailService emailService,
            IWebHostEnvironment environment,
            ApplicationDbContext context,
            IConfiguration configuration,
            IAuditService auditService,
            IReCaptchaService reCaptchaService)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _encryptionService = encryptionService;
            _emailService = emailService;
            _environment = environment;
            _context = context;
            _configuration = configuration;
            _auditService = auditService;
            _reCaptchaService = reCaptchaService;
        }

        // GET: Login
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Home");
            }

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        // POST: Login
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null, string? recaptchaToken = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Verify reCAPTCHA
            if (!string.IsNullOrEmpty(recaptchaToken))
            {
                var isValidRecaptcha = await _reCaptchaService.VerifyAsync(recaptchaToken);
                if (!isValidRecaptcha)
                {
                    await _auditService.LogAsync("Login Failed - reCAPTCHA", null, model.Email, false, "Invalid reCAPTCHA");
                    ModelState.AddModelError("", "reCAPTCHA verification failed");
                    return View(model);
                }
            }

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                await _auditService.LogAsync("Login Failed", null, model.Email, false, "User not found");
                ModelState.AddModelError("", "Invalid email or password");
                return View(model);
            }

            // Check if locked out
            if (await _userManager.IsLockedOutAsync(user))
            {
                var lockoutEnd = await _userManager.GetLockoutEndDateAsync(user);
                var remainingTime = lockoutEnd.Value - DateTimeOffset.Now;
                await _auditService.LogAsync("Login Failed - Locked", user.Id, user.Email, false, $"Account locked until {lockoutEnd}");
                ModelState.AddModelError("", $"Account locked. Try again in {Math.Ceiling(remainingTime.TotalMinutes)} minutes.");
                return View(model);
            }

            // Check max password age
            var maxAge = _configuration.GetValue<int>("PasswordPolicy:MaxPasswordAgeMinutes");
            var minutesSinceLastChange = (DateTime.Now - user.LastPasswordChange).TotalMinutes;
            if (minutesSinceLastChange > maxAge)
            {
                await _auditService.LogAsync("Login - Password Expired", user.Id, user.Email, true, "Password expired, redirected to change");
                TempData["PasswordExpired"] = "Your password has expired. Please change it.";
                return RedirectToAction("ChangePassword");
            }

            var result = await _signInManager.PasswordSignInAsync(
                user.UserName!,
                model.Password,
                isPersistent: false,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                await _userManager.ResetAccessFailedCountAsync(user);

                // Check if 2FA is enabled
                if (await _userManager.GetTwoFactorEnabledAsync(user))
                {
                    // Sign out temporarily - user must verify 2FA first
                    await _signInManager.SignOutAsync();

                    // Generate and send 2FA code via email
                    var code = new Random().Next(100000, 999999).ToString();
                    HttpContext.Session.SetString("2FA_Code", code);
                    HttpContext.Session.SetString("2FA_UserId", user.Id);
                    HttpContext.Session.SetString("2FA_Expiry", DateTime.Now.AddMinutes(5).ToString("o"));
                    HttpContext.Session.SetString("2FA_ReturnUrl", returnUrl ?? "");

                    await _emailService.Send2FACodeAsync(user.Email!, code);
                    await _auditService.LogAsync("2FA Code Sent", user.Id, user.Email, true, "Verification code sent via email");

                    return RedirectToAction("Verify2FA");
                }

                // Invalidate other sessions by updating security stamp
                await _userManager.UpdateSecurityStampAsync(user);
                await _signInManager.SignInAsync(user, isPersistent: false);

                HttpContext.Session.SetString("FullName", user.FullName);
                await _auditService.LogAsync("Login Success", user.Id, user.Email, true, "Successful login");
                return RedirectToLocal(returnUrl);
            }

            if (result.IsLockedOut)
            {
                await _auditService.LogAsync("Login Failed - Locked Out", user.Id, user.Email, false, "Account locked due to failed attempts");
                ModelState.AddModelError("", "Account locked due to multiple failed attempts. Try again in 1 minute.");
                return View(model);
            }

            var failedCount = await _userManager.GetAccessFailedCountAsync(user);
            var remainingAttempts = 3 - failedCount;

            await _auditService.LogAsync("Login Failed", user.Id, user.Email, false, $"Invalid password. {remainingAttempts} attempts remaining");
            ModelState.AddModelError("", $"Invalid email or password. {remainingAttempts} attempts remaining.");
            return View(model);
        }

        // GET: Register
        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        // POST: Register
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model, string? recaptchaToken = null)
        {
            // Process photo upload first to preserve it across validation failures
            string? photoPath = model.ExistingPhotoPath;

            if (model.Photo != null)
            {
                var allowedExtensions = new[] { ".jpg" };
                var extension = Path.GetExtension(model.Photo.FileName).ToLower();

                if (!allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError("Photo", "Only JPG images are allowed");
                }
                else if (model.Photo.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError("Photo", "Photo size cannot exceed 5MB");
                }
                else
                {
                    var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads");
                    Directory.CreateDirectory(uploadsFolder);

                    var uniqueFileName = Guid.NewGuid().ToString() + extension;
                    var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await model.Photo.CopyToAsync(fileStream);
                    }

                    photoPath = "/uploads/" + uniqueFileName;
                }
            }

            // Validate photo is present (either new upload or existing)
            if (string.IsNullOrEmpty(photoPath))
            {
                ModelState.AddModelError("Photo", "Photo is required");
            }
            else
            {
                // Clear Photo validation errors since we have a valid photo
                ModelState.Remove("Photo");
            }

            model.ExistingPhotoPath = photoPath;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // Verify reCAPTCHA
            if (!string.IsNullOrEmpty(recaptchaToken))
            {
                var isValidRecaptcha = await _reCaptchaService.VerifyAsync(recaptchaToken);
                if (!isValidRecaptcha)
                {
                    await _auditService.LogAsync("Registration Failed - reCAPTCHA", null, model.Email, false, "Invalid reCAPTCHA");
                    ModelState.AddModelError("", "reCAPTCHA verification failed");
                    return View(model);
                }
            }

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FullName = HtmlEncoder.Default.Encode(model.FullName),
                CreditCardNo = _encryptionService.Encrypt(model.CreditCardNo),
                Gender = HtmlEncoder.Default.Encode(model.Gender),
                MobileNo = model.MobileNo,
                DeliveryAddress = HtmlEncoder.Default.Encode(model.DeliveryAddress),
                PhotoPath = photoPath,
                AboutMe = HtmlEncoder.Default.Encode(model.AboutMe),
                CreatedDate = DateTime.Now,
                LastPasswordChange = DateTime.Now
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                // Save initial password to history
                _context.PasswordHistories.Add(new PasswordHistory
                {
                    UserId = user.Id,
                    PasswordHash = user.PasswordHash!,
                    ChangedDate = DateTime.Now
                });
                await _context.SaveChangesAsync();

                await _auditService.LogAsync("Registration Success", user.Id, user.Email, true, "New user registered");

                TempData["SuccessMessage"] = "Registration successful! Please login.";
                return RedirectToAction("Login");
            }

            // Consolidate duplicate email/username errors into a single message
            var hasDuplicateEmail = result.Errors.Any(e =>
                e.Code == "DuplicateEmail" || e.Code == "DuplicateUserName");

            if (hasDuplicateEmail)
            {
                ModelState.AddModelError("", "Email is already taken.");
                foreach (var error in result.Errors.Where(e =>
                    e.Code != "DuplicateEmail" && e.Code != "DuplicateUserName"))
                {
                    ModelState.AddModelError("", error.Description);
                }
            }
            else
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }
            }

            await _auditService.LogAsync("Registration Failed", null, model.Email, false, string.Join(", ", result.Errors.Select(e => e.Description)));
            return View(model);
        }

        // GET: Verify 2FA
        [HttpGet]
        public IActionResult Verify2FA()
        {
            var userId = HttpContext.Session.GetString("2FA_UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login");
            }

            return View(new Verify2FAViewModel());
        }

        // POST: Verify 2FA
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Verify2FA(Verify2FAViewModel model)
        {
            var userId = HttpContext.Session.GetString("2FA_UserId");
            var storedCode = HttpContext.Session.GetString("2FA_Code");
            var expiryStr = HttpContext.Session.GetString("2FA_Expiry");
            var returnUrl = HttpContext.Session.GetString("2FA_ReturnUrl");

            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(storedCode))
            {
                TempData["ErrorMessage"] = "Session expired. Please login again.";
                return RedirectToAction("Login");
            }

            // Check expiry
            if (DateTime.TryParse(expiryStr, out var expiry) && DateTime.Now > expiry)
            {
                HttpContext.Session.Remove("2FA_Code");
                HttpContext.Session.Remove("2FA_UserId");
                HttpContext.Session.Remove("2FA_Expiry");
                HttpContext.Session.Remove("2FA_ReturnUrl");
                await _auditService.LogAsync("2FA Failed", userId, null, false, "Code expired");
                TempData["ErrorMessage"] = "Verification code expired. Please login again.";
                return RedirectToAction("Login");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (model.Code != storedCode)
            {
                await _auditService.LogAsync("2FA Failed", userId, null, false, "Invalid code");
                ModelState.AddModelError("", "Invalid verification code. Please try again.");
                return View(model);
            }

            // Code is correct - sign in the user
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return RedirectToAction("Login");
            }

            await _signInManager.SignInAsync(user, isPersistent: false);
            HttpContext.Session.SetString("FullName", user.FullName);

            // Clear 2FA session data
            HttpContext.Session.Remove("2FA_Code");
            HttpContext.Session.Remove("2FA_UserId");
            HttpContext.Session.Remove("2FA_Expiry");
            HttpContext.Session.Remove("2FA_ReturnUrl");

            await _auditService.LogAsync("Login Success (2FA)", user.Id, user.Email, true, "Login with 2FA verification");
            return RedirectToLocal(returnUrl);
        }

        // POST: Resend 2FA Code
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resend2FACode()
        {
            var userId = HttpContext.Session.GetString("2FA_UserId");
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login");
            }

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return RedirectToAction("Login");
            }

            var code = new Random().Next(100000, 999999).ToString();
            HttpContext.Session.SetString("2FA_Code", code);
            HttpContext.Session.SetString("2FA_Expiry", DateTime.Now.AddMinutes(5).ToString("o"));

            await _emailService.Send2FACodeAsync(user.Email!, code);
            await _auditService.LogAsync("2FA Code Resent", user.Id, user.Email, true, "New verification code sent");

            TempData["SuccessMessage"] = "A new verification code has been sent to your email.";
            return RedirectToAction("Verify2FA");
        }

        // POST: Enable 2FA
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Enable2FA()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login");

            await _userManager.SetTwoFactorEnabledAsync(user, true);
            await _auditService.LogAsync("2FA Enabled", user.Id, user.Email, true, "Two-factor authentication enabled");

            TempData["SuccessMessage"] = "Two-factor authentication has been enabled. A verification code will be sent to your email on each login.";
            return RedirectToAction("Index", "Home");
        }

        // POST: Disable 2FA
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Disable2FA()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToAction("Login");

            await _userManager.SetTwoFactorEnabledAsync(user, false);
            await _auditService.LogAsync("2FA Disabled", user.Id, user.Email, true, "Two-factor authentication disabled");

            TempData["SuccessMessage"] = "Two-factor authentication has been disabled.";
            return RedirectToAction("Index", "Home");
        }

        // POST: Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            var user = await _userManager.GetUserAsync(User);
            await _auditService.LogAsync("Logout", user?.Id, user?.Email, true, "User logged out");
            await _signInManager.SignOutAsync();
            HttpContext.Session.Clear();
            return RedirectToAction("Login");
        }

        // GET: Change Password
        [HttpGet]
        [Authorize]
        public IActionResult ChangePassword()
        {
            return View();
        }

        // POST: Change Password
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login");
            }

            // Check minimum password age (1 day = 1440 minutes)
            var minAge = _configuration.GetValue<int>("PasswordPolicy:MinPasswordAgeMinutes");
            var minutesSinceLastChange = (DateTime.Now - user.LastPasswordChange).TotalMinutes;

            if (minutesSinceLastChange < minAge)
            {
                var minutesRemaining = Math.Ceiling(minAge - minutesSinceLastChange);
                await _auditService.LogAsync("Change Password Failed", user.Id, user.Email, false, $"Min age not met. {minutesRemaining} minute(s) remaining");
                ModelState.AddModelError("", $"Cannot change password yet. Wait {minutesRemaining} more minute(s).");
                return View(model);
            }

            // Check password reuse (last 2 passwords)
            var historyCount = _configuration.GetValue<int>("PasswordPolicy:PasswordHistoryCount");
            var recentPasswords = await _context.PasswordHistories
                .Where(ph => ph.UserId == user.Id)
                .OrderByDescending(ph => ph.ChangedDate)
                .Take(historyCount)
                .ToListAsync();

            var passwordHasher = _userManager.PasswordHasher;
            foreach (var history in recentPasswords)
            {
                var verifyResult = passwordHasher.VerifyHashedPassword(user, history.PasswordHash, model.NewPassword);
                if (verifyResult == PasswordVerificationResult.Success || verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    await _auditService.LogAsync("Change Password Failed", user.Id, user.Email, false, "Password reuse detected");
                    ModelState.AddModelError("", "Cannot reuse last 2 passwords");
                    return View(model);
                }
            }

            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);

            if (result.Succeeded)
            {
                // Update LastPasswordChange
                user.LastPasswordChange = DateTime.Now;
                await _userManager.UpdateAsync(user);

                // Save to password history
                _context.PasswordHistories.Add(new PasswordHistory
                {
                    UserId = user.Id,
                    PasswordHash = user.PasswordHash!,
                    ChangedDate = DateTime.Now
                });
                await _context.SaveChangesAsync();

                await _auditService.LogAsync("Change Password Success", user.Id, user.Email, true, "Password changed successfully");
                await _signInManager.RefreshSignInAsync(user);
                TempData["SuccessMessage"] = "Password changed successfully!";
                return RedirectToAction("Index", "Home");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            await _auditService.LogAsync("Change Password Failed", user.Id, user.Email, false, string.Join(", ", result.Errors.Select(e => e.Description)));
            return View(model);
        }

        // GET: Forgot Password
        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        // POST: Forgot Password
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
            {
                await _auditService.LogAsync("Forgot Password", null, model.Email, false, "Email not found");
                TempData["ErrorMessage"] = "No account found with this email address.";
                return View();
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetLink = Url.Action("ResetPassword", "Account",
                new { token = token, email = model.Email },
                protocol: HttpContext.Request.Scheme);

            await _emailService.SendPasswordResetEmailAsync(user.Email, resetLink!);
            await _auditService.LogAsync("Forgot Password", user.Id, user.Email, true, "Reset link sent");

            TempData["SuccessMessage"] = "Password reset link has been sent to your email.";
            return View();
        }

        // GET: Reset Password
        [HttpGet]
        public IActionResult ResetPassword(string? token = null, string? email = null)
        {
            if (token == null || email == null)
            {
                ViewBag.Error = "Invalid reset link";
            }

            var model = new ResetPasswordViewModel { Token = token, Email = email };
            return View(model);
        }

        // POST: Reset Password
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.FindByEmailAsync(model.Email!);
            if (user == null)
            {
                TempData["SuccessMessage"] = "Password reset successfully! Please login.";
                return RedirectToAction("Login");
            }

            // Check password reuse
            var historyCount = _configuration.GetValue<int>("PasswordPolicy:PasswordHistoryCount");
            var recentPasswords = await _context.PasswordHistories
                .Where(ph => ph.UserId == user.Id)
                .OrderByDescending(ph => ph.ChangedDate)
                .Take(historyCount)
                .ToListAsync();

            var passwordHasher = _userManager.PasswordHasher;
            foreach (var history in recentPasswords)
            {
                var verifyResult = passwordHasher.VerifyHashedPassword(user, history.PasswordHash, model.NewPassword);
                if (verifyResult == PasswordVerificationResult.Success || verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    await _auditService.LogAsync("Reset Password Failed", user.Id, user.Email, false, "Password reuse detected");
                    ModelState.AddModelError("", "Cannot reuse last 2 passwords");
                    return View(model);
                }
            }

            var result = await _userManager.ResetPasswordAsync(user, model.Token!, model.NewPassword);

            if (result.Succeeded)
            {
                // Update LastPasswordChange
                user.LastPasswordChange = DateTime.Now;
                await _userManager.UpdateAsync(user);

                // Save to password history
                _context.PasswordHistories.Add(new PasswordHistory
                {
                    UserId = user.Id,
                    PasswordHash = user.PasswordHash!,
                    ChangedDate = DateTime.Now
                });
                await _context.SaveChangesAsync();

                await _auditService.LogAsync("Reset Password Success", user.Id, user.Email, true, "Password reset via email link");
                TempData["SuccessMessage"] = "Password reset successfully! Please login.";
                return RedirectToAction("Login");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            await _auditService.LogAsync("Reset Password Failed", user.Id, user.Email, false, string.Join(", ", result.Errors.Select(e => e.Description)));
            return View(model);
        }

        // POST: Check Password Strength
        [HttpPost]
        [AllowAnonymous]
        public IActionResult CheckPasswordStrength([FromBody] PasswordCheckRequest request)
        {
            var password = request?.Password ?? string.Empty;
            var strength = "weak";
            var message = "Weak password";

            if (password.Length >= 12
                && password.Any(char.IsUpper)
                && password.Any(char.IsLower)
                && password.Any(char.IsDigit)
                && password.Any(ch => !char.IsLetterOrDigit(ch)))
            {
                strength = "strong";
                message = "Strong password";
            }
            else if (password.Length >= 8
                && (password.Any(char.IsUpper) || password.Any(char.IsLower))
                && (password.Any(char.IsDigit) || password.Any(ch => !char.IsLetterOrDigit(ch))))
            {
                strength = "medium";
                message = "Medium password";
            }

            return Json(new { strength, message });
        }

        // POST: Keep session alive
        [HttpPost]
        [Authorize]
        public IActionResult KeepAlive()
        {
            return Ok(new { success = true, message = "Session extended" });
        }

        private IActionResult RedirectToLocal(string? returnUrl)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }
            return RedirectToAction("Index", "Home");
        }
    }

    public class PasswordCheckRequest
    {
        public string? Password { get; set; }
    }
}
