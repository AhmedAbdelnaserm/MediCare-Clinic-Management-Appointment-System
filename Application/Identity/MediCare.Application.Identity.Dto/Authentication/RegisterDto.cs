using System.ComponentModel.DataAnnotations;

namespace MediCare.Application.Identity.Dto.Authentication
{
    public class RegisterDto
    {
        [EmailAddress(ErrorMessage ="Invalid Email Address")]
        public string Email { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
}
