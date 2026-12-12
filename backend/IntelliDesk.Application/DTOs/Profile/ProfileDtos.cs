using System.ComponentModel.DataAnnotations;

namespace IntelliDesk.Application.DTOs.Profile;

public class ProfileDto
{
    public int UserId { get; set; }
    public string EmployeeNo { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public string? ProfilePictureUrl { get; set; }
}

public class UpdateProfileRequest
{
    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    public string? CurrentPassword { get; set; }

    [MinLength(8)]
    public string? NewPassword { get; set; }
}
