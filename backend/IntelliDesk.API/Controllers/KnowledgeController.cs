using IntelliDesk.API.Extensions;
using IntelliDesk.Application.DTOs.Knowledge;
using IntelliDesk.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace IntelliDesk.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "IT_Support,Admin")]
public class KnowledgeController : ControllerBase
{
    private readonly IKnowledgeService _knowledgeService;

    public KnowledgeController(IKnowledgeService knowledgeService)
    {
        _knowledgeService = knowledgeService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<KnowledgeArticleDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<KnowledgeArticleDto>>> Search(
        [FromQuery] string? keyword,
        [FromQuery] int? categoryId,
        CancellationToken cancellationToken)
    {
        var role = User.GetUserRole();
        var articles = await _knowledgeService.SearchArticlesAsync(keyword, categoryId, role, cancellationToken);
        return Ok(articles);
    }

    [HttpPost]
    [Authorize(Roles = "IT_Support,Admin")]
    [ProducesResponseType(typeof(KnowledgeArticleDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<KnowledgeArticleDto>> CreateDraft(
        [FromBody] CreateKnowledgeArticleRequest request,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var created = await _knowledgeService.CreateDraftAsync(request, userId, ipAddress, cancellationToken);
        return CreatedAtAction(nameof(Search), new { categoryId = created.CategoryId }, created);
    }

    [HttpPatch("{id:long}/publish")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(KnowledgeArticleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<KnowledgeArticleDto>> Publish(
        long id,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var published = await _knowledgeService.PublishArticleAsync(id, userId, ipAddress, cancellationToken);
        return Ok(published);
    }

    [HttpPatch("{id:long}/archive")]
    [Authorize(Roles = "Admin")]
    [ProducesResponseType(typeof(KnowledgeArticleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<KnowledgeArticleDto>> Archive(
        long id,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var ipAddress = Request.GetClientIpAddress(HttpContext);

        var archived = await _knowledgeService.ArchiveArticleAsync(id, userId, ipAddress, cancellationToken);
        return Ok(archived);
    }
}
