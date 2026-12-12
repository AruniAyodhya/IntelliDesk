using IntelliDesk.API.Extensions;
using IntelliDesk.Application.DTOs.Admin;
using IntelliDesk.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IntelliDesk.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly IAdminService _adminService;

    public AdminController(IAdminService adminService)
    {
        _adminService = adminService;
    }

    // ==================== USERS ====================

    [HttpGet("users")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminUserDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> GetUsers(CancellationToken cancellationToken)
    {
        var users = await _adminService.GetUsersAsync(cancellationToken);
        return Ok(users);
    }

    [HttpPost("users")]
    [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminUserDto>> CreateUser(
        [FromBody] CreateAdminUserRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var created = await _adminService.CreateUserAsync(request, actorId, ipAddress, cancellationToken);
        return CreatedAtAction(nameof(GetUsers), new { id = created.UserId }, created);
    }

    [HttpPatch("users/{id:int}")]
    [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserDto>> UpdateUser(
        int id,
        [FromBody] UpdateAdminUserRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var updated = await _adminService.UpdateUserAsync(id, request, actorId, ipAddress, cancellationToken);
        return Ok(updated);
    }

    [HttpPatch("users/{id:int}/status")]
    [ProducesResponseType(typeof(AdminUserDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserDto>> UpdateUserStatus(
        int id,
        [FromBody] UpdateUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var updated = await _adminService.UpdateUserStatusAsync(id, request.IsActive, actorId, ipAddress, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("users/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateUser(int id, CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        await _adminService.DeactivateUserAsync(id, actorId, ipAddress, cancellationToken);
        return NoContent();
    }

    // ==================== CATEGORIES ====================

    [HttpGet("categories")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminCategoryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminCategoryDto>>> GetCategories(CancellationToken cancellationToken)
    {
        var categories = await _adminService.GetCategoriesAsync(cancellationToken);
        return Ok(categories);
    }

    [HttpPost("categories")]
    [ProducesResponseType(typeof(AdminCategoryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminCategoryDto>> CreateCategory(
        [FromBody] CreateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var created = await _adminService.CreateCategoryAsync(request, actorId, ipAddress, cancellationToken);
        return CreatedAtAction(nameof(GetCategories), new { id = created.CategoryId }, created);
    }

    [HttpPatch("categories/{id:int}")]
    [ProducesResponseType(typeof(AdminCategoryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminCategoryDto>> UpdateCategory(
        int id,
        [FromBody] UpdateCategoryRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var updated = await _adminService.UpdateCategoryAsync(id, request, actorId, ipAddress, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("categories/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateCategory(int id, CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        await _adminService.DeactivateCategoryAsync(id, actorId, ipAddress, cancellationToken);
        return NoContent();
    }

    // ==================== DEPARTMENTS ====================

    [HttpGet("departments")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminDepartmentDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AdminDepartmentDto>>> GetDepartments(CancellationToken cancellationToken)
    {
        var departments = await _adminService.GetDepartmentsAsync(cancellationToken);
        return Ok(departments);
    }

    [HttpPost("departments")]
    [ProducesResponseType(typeof(AdminDepartmentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AdminDepartmentDto>> CreateDepartment(
        [FromBody] CreateDepartmentRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var created = await _adminService.CreateDepartmentAsync(request, actorId, ipAddress, cancellationToken);
        return CreatedAtAction(nameof(GetDepartments), new { id = created.DepartmentId }, created);
    }

    [HttpPatch("departments/{id:int}")]
    [ProducesResponseType(typeof(AdminDepartmentDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminDepartmentDto>> UpdateDepartment(
        int id,
        [FromBody] UpdateDepartmentRequest request,
        CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var updated = await _adminService.UpdateDepartmentAsync(id, request, actorId, ipAddress, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("departments/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeactivateDepartment(int id, CancellationToken cancellationToken)
    {
        var actorId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        await _adminService.DeactivateDepartmentAsync(id, actorId, ipAddress, cancellationToken);
        return NoContent();
    }
}
