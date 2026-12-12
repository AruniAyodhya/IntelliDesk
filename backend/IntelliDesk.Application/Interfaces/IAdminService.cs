using IntelliDesk.Application.DTOs.Admin;

namespace IntelliDesk.Application.Interfaces;

public interface IAdminService
{
    // Users
    Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(CancellationToken cancellationToken = default);
    Task<AdminUserDto> CreateUserAsync(CreateAdminUserRequest request, int actorId, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AdminUserDto> UpdateUserAsync(int userId, UpdateAdminUserRequest request, int actorId, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AdminUserDto> UpdateUserStatusAsync(int userId, bool isActive, int actorId, string? ipAddress, CancellationToken cancellationToken = default);
    Task DeactivateUserAsync(int userId, int actorId, string? ipAddress, CancellationToken cancellationToken = default);

    // Categories
    Task<IReadOnlyList<AdminCategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken = default);
    Task<AdminCategoryDto> CreateCategoryAsync(CreateCategoryRequest request, int actorId, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AdminCategoryDto> UpdateCategoryAsync(int categoryId, UpdateCategoryRequest request, int actorId, string? ipAddress, CancellationToken cancellationToken = default);
    Task DeactivateCategoryAsync(int categoryId, int actorId, string? ipAddress, CancellationToken cancellationToken = default);

    // Departments
    Task<IReadOnlyList<AdminDepartmentDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default);
    Task<AdminDepartmentDto> CreateDepartmentAsync(CreateDepartmentRequest request, int actorId, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AdminDepartmentDto> UpdateDepartmentAsync(int departmentId, UpdateDepartmentRequest request, int actorId, string? ipAddress, CancellationToken cancellationToken = default);
    Task DeactivateDepartmentAsync(int departmentId, int actorId, string? ipAddress, CancellationToken cancellationToken = default);
}
