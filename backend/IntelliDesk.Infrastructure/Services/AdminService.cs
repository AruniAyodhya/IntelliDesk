using IntelliDesk.Application.DTOs.Admin;
using IntelliDesk.Application.Exceptions;
using IntelliDesk.Application.Interfaces;
using IntelliDesk.Domain.Entities;
using IntelliDesk.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IntelliDesk.Infrastructure.Services;

public class AdminService : IAdminService
{
    private readonly AppDbContext _db;

    public AdminService(AppDbContext db)
    {
        _db = db;
    }

    // ==================== USERS ====================

    public async Task<IReadOnlyList<AdminUserDto>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Users
            .AsNoTracking()
            .Include(u => u.Role)
            .Include(u => u.Department)
            .OrderBy(u => u.UserId)
            .Select(u => new AdminUserDto
            {
                UserId = u.UserId,
                EmployeeNo = u.EmployeeNo,
                FullName = u.FullName,
                Email = u.Email,
                RoleId = u.RoleId,
                RoleName = u.Role.RoleName,
                DepartmentId = u.DepartmentId,
                DepartmentName = u.Department.Name,
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<AdminUserDto> CreateUserAsync(
        CreateAdminUserRequest request,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var employeeNo = string.IsNullOrWhiteSpace(request.EmployeeNo)
            ? await GenerateNextEmployeeNoAsync(cancellationToken)
            : request.EmployeeNo.Trim();

        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken))
            throw new BusinessRuleException($"A user with email '{normalizedEmail}' already exists.");

        if (await _db.Users.AnyAsync(u => u.EmployeeNo.ToLower() == employeeNo.ToLower(), cancellationToken))
            throw new BusinessRuleException($"A user with employee number '{employeeNo}' already exists.");

        var role = await _db.Roles
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.RoleId == request.RoleId && r.IsActive, cancellationToken)
            ?? throw new BusinessRuleException($"Role with ID {request.RoleId} was not found or is inactive.");

        var department = await _db.Departments
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DepartmentId == request.DepartmentId && d.IsActive, cancellationToken)
            ?? throw new BusinessRuleException($"Department with ID {request.DepartmentId} was not found or is inactive.");

        var now = DateTime.UtcNow;
        var user = new User
        {
            EmployeeNo = employeeNo,
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            RoleId = role.RoleId,
            DepartmentId = department.DepartmentId,
            IsActive = true,
            CreatedAt = now
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        AddAuditLog(actorId, "USER_CREATED", "User", user.UserId.ToString(),
            $"Created user '{user.Email}' ({user.EmployeeNo}) with role '{role.RoleName}'.", ipAddress, now);
        await _db.SaveChangesAsync(cancellationToken);

        return new AdminUserDto
        {
            UserId = user.UserId,
            EmployeeNo = user.EmployeeNo,
            FullName = user.FullName,
            Email = user.Email,
            RoleId = user.RoleId,
            RoleName = role.RoleName,
            DepartmentId = user.DepartmentId,
            DepartmentName = department.Name,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<AdminUserDto> UpdateUserAsync(
        int userId,
        UpdateAdminUserRequest request,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var user = await _db.Users
            .Include(u => u.Role)
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
            ?? throw new NotFoundException($"User with ID {userId} was not found.");

        if (!string.IsNullOrWhiteSpace(request.FullName))
            user.FullName = request.FullName.Trim();

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var normalizedEmail = request.Email.Trim().ToLowerInvariant();
            if (!string.Equals(user.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase) &&
                await _db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail && u.UserId != userId, cancellationToken))
            {
                throw new BusinessRuleException($"A user with email '{normalizedEmail}' already exists.");
            }
            user.Email = normalizedEmail;
        }

        if (!string.IsNullOrWhiteSpace(request.Password))
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        if (request.RoleId.HasValue && request.RoleId.Value != user.RoleId)
        {
            var role = await _db.Roles
                .FirstOrDefaultAsync(r => r.RoleId == request.RoleId.Value && r.IsActive, cancellationToken)
                ?? throw new BusinessRuleException($"Role with ID {request.RoleId.Value} was not found or is inactive.");
            user.RoleId = role.RoleId;
            user.Role = role;
        }

        if (request.DepartmentId.HasValue && request.DepartmentId.Value != user.DepartmentId)
        {
            var department = await _db.Departments
                .FirstOrDefaultAsync(d => d.DepartmentId == request.DepartmentId.Value && d.IsActive, cancellationToken)
                ?? throw new BusinessRuleException($"Department with ID {request.DepartmentId.Value} was not found or is inactive.");
            user.DepartmentId = department.DepartmentId;
            user.Department = department;
        }

        if (request.IsActive.HasValue)
        {
            if (userId == actorId && !request.IsActive.Value)
                throw new BusinessRuleException("You cannot deactivate your own currently logged-in account.");
            user.IsActive = request.IsActive.Value;
        }

        AddAuditLog(actorId, "USER_UPDATED", "User", user.UserId.ToString(),
            $"Updated user '{user.Email}'.", ipAddress, DateTime.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);

        return new AdminUserDto
        {
            UserId = user.UserId,
            EmployeeNo = user.EmployeeNo,
            FullName = user.FullName,
            Email = user.Email,
            RoleId = user.RoleId,
            RoleName = user.Role.RoleName,
            DepartmentId = user.DepartmentId,
            DepartmentName = user.Department.Name,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<AdminUserDto> UpdateUserStatusAsync(
        int userId,
        bool isActive,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (userId == actorId && !isActive)
            throw new BusinessRuleException("You cannot deactivate your own currently logged-in account.");

        var user = await _db.Users
            .Include(u => u.Role)
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
            ?? throw new NotFoundException($"User with ID {userId} was not found.");

        user.IsActive = isActive;

        AddAuditLog(
            actorId,
            isActive ? "USER_ACTIVATED" : "USER_DEACTIVATED",
            "User",
            user.UserId.ToString(),
            $"{(isActive ? "Activated" : "Deactivated")} user '{user.Email}'.",
            ipAddress,
            DateTime.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);

        return new AdminUserDto
        {
            UserId = user.UserId,
            EmployeeNo = user.EmployeeNo,
            FullName = user.FullName,
            Email = user.Email,
            RoleId = user.RoleId,
            RoleName = user.Role.RoleName,
            DepartmentId = user.DepartmentId,
            DepartmentName = user.Department.Name,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task DeactivateUserAsync(
        int userId,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        if (userId == actorId)
            throw new BusinessRuleException("You cannot deactivate your own currently logged-in account.");

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.UserId == userId, cancellationToken)
            ?? throw new NotFoundException($"User with ID {userId} was not found.");

        user.IsActive = false;

        AddAuditLog(actorId, "USER_DEACTIVATED", "User", user.UserId.ToString(),
            $"Soft-deactivated user '{user.Email}'.", ipAddress, DateTime.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);
    }

    // ==================== CATEGORIES ====================

    public async Task<IReadOnlyList<AdminCategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Categories
            .AsNoTracking()
            .Include(c => c.DefaultDepartment)
            .OrderBy(c => c.CategoryId)
            .Select(c => new AdminCategoryDto
            {
                CategoryId = c.CategoryId,
                Name = c.Name,
                DefaultDepartmentId = c.DefaultDepartmentId,
                DefaultDepartmentName = c.DefaultDepartment.Name,
                IsActive = c.IsActive
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<AdminCategoryDto> CreateCategoryAsync(
        CreateCategoryRequest request,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (await _db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower(), cancellationToken))
            throw new BusinessRuleException($"Category '{name}' already exists.");

        var department = await _db.Departments
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DepartmentId == request.DefaultDepartmentId && d.IsActive, cancellationToken)
            ?? throw new BusinessRuleException($"Department with ID {request.DefaultDepartmentId} was not found or is inactive.");

        var category = new Category
        {
            Name = name,
            DefaultDepartmentId = department.DepartmentId,
            IsActive = true
        };

        _db.Categories.Add(category);
        await _db.SaveChangesAsync(cancellationToken);

        AddAuditLog(actorId, "CATEGORY_CREATED", "Category", category.CategoryId.ToString(),
            $"Created category '{category.Name}'.", ipAddress, DateTime.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);

        return new AdminCategoryDto
        {
            CategoryId = category.CategoryId,
            Name = category.Name,
            DefaultDepartmentId = category.DefaultDepartmentId,
            DefaultDepartmentName = department.Name,
            IsActive = category.IsActive
        };
    }

    public async Task<AdminCategoryDto> UpdateCategoryAsync(
        int categoryId,
        UpdateCategoryRequest request,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var category = await _db.Categories
            .Include(c => c.DefaultDepartment)
            .FirstOrDefaultAsync(c => c.CategoryId == categoryId, cancellationToken)
            ?? throw new NotFoundException($"Category with ID {categoryId} was not found.");

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            var name = request.Name.Trim();
            if (!string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase) &&
                await _db.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower() && c.CategoryId != categoryId, cancellationToken))
            {
                throw new BusinessRuleException($"Category '{name}' already exists.");
            }
            category.Name = name;
        }

        if (request.DefaultDepartmentId.HasValue && request.DefaultDepartmentId.Value != category.DefaultDepartmentId)
        {
            var department = await _db.Departments
                .FirstOrDefaultAsync(d => d.DepartmentId == request.DefaultDepartmentId.Value && d.IsActive, cancellationToken)
                ?? throw new BusinessRuleException($"Department with ID {request.DefaultDepartmentId.Value} was not found or is inactive.");
            category.DefaultDepartmentId = department.DepartmentId;
            category.DefaultDepartment = department;
        }

        if (request.IsActive.HasValue)
            category.IsActive = request.IsActive.Value;

        AddAuditLog(actorId, "CATEGORY_UPDATED", "Category", category.CategoryId.ToString(),
            $"Updated category '{category.Name}'.", ipAddress, DateTime.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);

        return new AdminCategoryDto
        {
            CategoryId = category.CategoryId,
            Name = category.Name,
            DefaultDepartmentId = category.DefaultDepartmentId,
            DefaultDepartmentName = category.DefaultDepartment.Name,
            IsActive = category.IsActive
        };
    }

    public async Task DeactivateCategoryAsync(
        int categoryId,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var category = await _db.Categories
            .FirstOrDefaultAsync(c => c.CategoryId == categoryId, cancellationToken)
            ?? throw new NotFoundException($"Category with ID {categoryId} was not found.");

        category.IsActive = false;

        AddAuditLog(actorId, "CATEGORY_DEACTIVATED", "Category", category.CategoryId.ToString(),
            $"Soft-deactivated category '{category.Name}'.", ipAddress, DateTime.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);
    }

    // ==================== DEPARTMENTS ====================

    public async Task<IReadOnlyList<AdminDepartmentDto>> GetDepartmentsAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Departments
            .AsNoTracking()
            .OrderBy(d => d.DepartmentId)
            .Select(d => new AdminDepartmentDto
            {
                DepartmentId = d.DepartmentId,
                Name = d.Name,
                SupportEmail = d.SupportEmail,
                IsActive = d.IsActive
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<AdminDepartmentDto> CreateDepartmentAsync(
        CreateDepartmentRequest request,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (await _db.Departments.AnyAsync(d => d.Name.ToLower() == name.ToLower(), cancellationToken))
            throw new BusinessRuleException($"Department '{name}' already exists.");

        var department = new Department
        {
            Name = name,
            SupportEmail = string.IsNullOrWhiteSpace(request.SupportEmail) ? null : request.SupportEmail.Trim(),
            IsActive = true
        };

        _db.Departments.Add(department);
        await _db.SaveChangesAsync(cancellationToken);

        AddAuditLog(actorId, "DEPARTMENT_CREATED", "Department", department.DepartmentId.ToString(),
            $"Created department '{department.Name}'.", ipAddress, DateTime.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);

        return new AdminDepartmentDto
        {
            DepartmentId = department.DepartmentId,
            Name = department.Name,
            SupportEmail = department.SupportEmail,
            IsActive = department.IsActive
        };
    }

    public async Task<AdminDepartmentDto> UpdateDepartmentAsync(
        int departmentId,
        UpdateDepartmentRequest request,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var department = await _db.Departments
            .FirstOrDefaultAsync(d => d.DepartmentId == departmentId, cancellationToken)
            ?? throw new NotFoundException($"Department with ID {departmentId} was not found.");

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            var name = request.Name.Trim();
            if (!string.Equals(department.Name, name, StringComparison.OrdinalIgnoreCase) &&
                await _db.Departments.AnyAsync(d => d.Name.ToLower() == name.ToLower() && d.DepartmentId != departmentId, cancellationToken))
            {
                throw new BusinessRuleException($"Department '{name}' already exists.");
            }
            department.Name = name;
        }

        if (request.SupportEmail is not null)
            department.SupportEmail = string.IsNullOrWhiteSpace(request.SupportEmail) ? null : request.SupportEmail.Trim();

        if (request.IsActive.HasValue)
            department.IsActive = request.IsActive.Value;

        AddAuditLog(actorId, "DEPARTMENT_UPDATED", "Department", department.DepartmentId.ToString(),
            $"Updated department '{department.Name}'.", ipAddress, DateTime.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);

        return new AdminDepartmentDto
        {
            DepartmentId = department.DepartmentId,
            Name = department.Name,
            SupportEmail = department.SupportEmail,
            IsActive = department.IsActive
        };
    }

    public async Task DeactivateDepartmentAsync(
        int departmentId,
        int actorId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var department = await _db.Departments
            .FirstOrDefaultAsync(d => d.DepartmentId == departmentId, cancellationToken)
            ?? throw new NotFoundException($"Department with ID {departmentId} was not found.");

        department.IsActive = false;

        AddAuditLog(actorId, "DEPARTMENT_DEACTIVATED", "Department", department.DepartmentId.ToString(),
            $"Soft-deactivated department '{department.Name}'.", ipAddress, DateTime.UtcNow);
        await _db.SaveChangesAsync(cancellationToken);
    }

    private async Task<string> GenerateNextEmployeeNoAsync(CancellationToken cancellationToken)
    {
        var existingNos = await _db.Users
            .AsNoTracking()
            .Select(u => u.EmployeeNo)
            .ToListAsync(cancellationToken);

        var maxNum = 0;
        foreach (var no in existingNos)
        {
            if (string.IsNullOrWhiteSpace(no)) continue;
            var parts = no.Split('-', StringSplitOptions.RemoveEmptyEntries);
            var lastPart = parts.Length > 0 ? parts[^1] : no;
            if (int.TryParse(lastPart, out var parsed) && parsed > maxNum)
            {
                maxNum = parsed;
            }
        }

        return $"EMP-{maxNum + 1:D3}";
    }

    private void AddAuditLog(
        int actorId,
        string action,
        string entityType,
        string entityId,
        string details,
        string? ipAddress,
        DateTime createdAt)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId.Length <= 50 ? entityId : entityId[..50],
            Details = details,
            IpAddress = string.IsNullOrEmpty(ipAddress) ? ipAddress : (ipAddress.Length <= 45 ? ipAddress : ipAddress[..45]),
            CreatedAt = createdAt
        });
    }
}
