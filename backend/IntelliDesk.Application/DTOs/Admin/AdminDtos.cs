using System.ComponentModel.DataAnnotations;

namespace IntelliDesk.Application.DTOs.Admin;

public class AdminUserDto
{
    public int UserId { get; set; }
    public string EmployeeNo { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateAdminUserRequest
{
    [MaxLength(30)]
    public string? EmployeeNo { get; set; }

    [Required]
    [MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(8)]
    public string Password { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int RoleId { get; set; }

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }
}

public class UpdateAdminUserRequest
{
    [MaxLength(150)]
    public string? FullName { get; set; }

    [EmailAddress]
    [MaxLength(254)]
    public string? Email { get; set; }

    [MinLength(8)]
    public string? Password { get; set; }

    public int? RoleId { get; set; }
    public int? DepartmentId { get; set; }
    public bool? IsActive { get; set; }
}

public class UpdateUserStatusRequest
{
    [Required]
    public bool IsActive { get; set; }
}

public class AdminCategoryDto
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DefaultDepartmentId { get; set; }
    public string DefaultDepartmentName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class CreateCategoryRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DefaultDepartmentId { get; set; }
}

public class UpdateCategoryRequest
{
    [MaxLength(100)]
    public string? Name { get; set; }

    public int? DefaultDepartmentId { get; set; }
    public bool? IsActive { get; set; }
}

public class AdminDepartmentDto
{
    public int DepartmentId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? SupportEmail { get; set; }
    public bool IsActive { get; set; }
}

public class CreateDepartmentRequest
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [EmailAddress]
    [MaxLength(254)]
    public string? SupportEmail { get; set; }
}

public class UpdateDepartmentRequest
{
    [MaxLength(100)]
    public string? Name { get; set; }

    [EmailAddress]
    [MaxLength(254)]
    public string? SupportEmail { get; set; }

    public bool? IsActive { get; set; }
}
