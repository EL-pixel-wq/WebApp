using System.ComponentModel.DataAnnotations;

namespace WebApp.ViewModel
{
    public class EditProfileViewModel
    {
        [Required(ErrorMessage = "Full Name is required")]
        [StringLength(100, ErrorMessage = "Full Name cannot exceed 100 characters")]
        [RegularExpression(@"^[a-zA-Z\s]+$", ErrorMessage = "Full Name can only contain letters and spaces")]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Gender is required")]
        public string Gender { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mobile Number is required")]
        [RegularExpression(@"^\+?\d{8,15}$", ErrorMessage = "Mobile Number must be 8-15 digits (optional + prefix)")]
        [Display(Name = "Mobile Number")]
        public string MobileNo { get; set; } = string.Empty;

        [Required(ErrorMessage = "Delivery Address is required")]
        [StringLength(500, ErrorMessage = "Delivery Address cannot exceed 500 characters")]
        [Display(Name = "Delivery Address")]
        public string DeliveryAddress { get; set; } = string.Empty;

        [StringLength(1000)]
        [Display(Name = "About Me")]
        public string AboutMe { get; set; } = string.Empty;

        [Display(Name = "Photo (JPG only)")]
        public IFormFile? Photo { get; set; }

        public string? ExistingPhotoPath { get; set; }
    }
}
