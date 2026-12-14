using System.ComponentModel.DataAnnotations;

namespace DocumentPortal.ViewModels.Institutions
{
    /// <summary>Institution data entered in forms (institution and registration request).</summary>
    public class InstitutionInput
    {
        [Display(Name = "Institution name")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(200, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Short name")]
        [StringLength(50, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? ShortName { get; set; }

        [Display(Name = "Code")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(30, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression(@"^\s*[A-Za-z0-9][A-Za-z0-9._\-]*\s*$", ErrorMessage = "The code may contain only letters, digits, dot, dash and underscore.")]
        public string Code { get; set; } = string.Empty;

        [Display(Name = "Fiscal code")]
        [StringLength(20, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? FiscalCode { get; set; }

        [Display(Name = "Address")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(250, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string Address { get; set; } = string.Empty;

        [Display(Name = "City")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(100, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string City { get; set; } = string.Empty;

        [Display(Name = "County")]
        [Required(ErrorMessage = "The {0} field is required.")]
        [StringLength(100, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string County { get; set; } = string.Empty;

        [Display(Name = "Email")]
        [StringLength(150, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [EmailAddress(ErrorMessage = "The {0} field is not a valid e-mail address.")]
        public string? Email { get; set; }

        [Display(Name = "Phone")]
        [StringLength(30, ErrorMessage = "The {0} field must have at most {1} characters.")]
        [RegularExpression(@"^[0-9+()./\-\s]*$", ErrorMessage = "The {0} field is not a valid phone number.")]
        public string? Phone { get; set; }

        [Display(Name = "Website")]
        [StringLength(200, ErrorMessage = "The {0} field must have at most {1} characters.")]
        public string? Website { get; set; }

        /// <summary>Trims values, upper-cases the code and turns empty optional values into null.</summary>
        public void Normalize()
        {
            Name = (Name ?? string.Empty).Trim();
            ShortName = Clean(ShortName);
            Code = (Code ?? string.Empty).Trim().ToUpperInvariant();
            FiscalCode = Clean(FiscalCode);
            Address = (Address ?? string.Empty).Trim();
            City = (City ?? string.Empty).Trim();
            County = (County ?? string.Empty).Trim();
            Email = Clean(Email);
            Phone = Clean(Phone);
            Website = Clean(Website);
        }

        private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
