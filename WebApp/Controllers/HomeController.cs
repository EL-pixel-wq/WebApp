using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Text.Encodings.Web;
using WebApp.Models;
using WebApp.Services;
using WebApp.ViewModel;

namespace WebApp.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEncryptionService _encryptionService;
        private readonly IWebHostEnvironment _environment;

        public HomeController(
            UserManager<ApplicationUser> userManager,
            IEncryptionService encryptionService,
            IWebHostEnvironment environment)
        {
            _userManager = userManager;
            _encryptionService = encryptionService;
            _environment = environment;
        }

        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Decrypt credit card and mask all but last 4 digits
            var decryptedCard = _encryptionService.Decrypt(user.CreditCardNo);
            if (decryptedCard.Length > 4)
            {
                ViewBag.DecryptedCreditCard = new string('*', decryptedCard.Length - 4) + decryptedCard.Substring(decryptedCard.Length - 4);
            }
            else
            {
                ViewBag.DecryptedCreditCard = decryptedCard;
            }

            return View(user);
        }

        // GET: Edit Profile
        [HttpGet]
        public async Task<IActionResult> EditProfile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var model = new EditProfileViewModel
            {
                FullName = user.FullName,
                Gender = user.Gender,
                MobileNo = user.MobileNo,
                DeliveryAddress = user.DeliveryAddress,
                AboutMe = user.AboutMe,
                ExistingPhotoPath = user.PhotoPath
            };

            return View(model);
        }

        // POST: Edit Profile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(EditProfileViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            user.FullName = HtmlEncoder.Default.Encode(model.FullName);
            user.Gender = HtmlEncoder.Default.Encode(model.Gender);
            user.MobileNo = model.MobileNo;
            user.DeliveryAddress = HtmlEncoder.Default.Encode(model.DeliveryAddress);
            user.AboutMe = HtmlEncoder.Default.Encode(model.AboutMe);

            // Handle photo upload
            if (model.Photo != null)
            {
                var allowedExtensions = new[] { ".jpg", ".jpeg" };
                var extension = Path.GetExtension(model.Photo.FileName).ToLower();

                if (!allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError("Photo", "Only JPG images are allowed");
                    return View(model);
                }

                if (model.Photo.Length > 5 * 1024 * 1024)
                {
                    ModelState.AddModelError("Photo", "Photo size cannot exceed 5MB");
                    return View(model);
                }

                var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads");
                Directory.CreateDirectory(uploadsFolder);

                var uniqueFileName = Guid.NewGuid().ToString() + extension;
                var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await model.Photo.CopyToAsync(fileStream);
                }

                user.PhotoPath = "/uploads/" + uniqueFileName;
            }

            var result = await _userManager.UpdateAsync(user);

            if (result.Succeeded)
            {
                HttpContext.Session.SetString("FullName", user.FullName);
                TempData["SuccessMessage"] = "Profile updated successfully!";
                return RedirectToAction("Index");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }

            return View(model);
        }
    }
}
