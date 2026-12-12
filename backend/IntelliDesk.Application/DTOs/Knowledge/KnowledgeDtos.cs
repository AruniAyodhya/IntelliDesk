using System.ComponentModel.DataAnnotations;

namespace IntelliDesk.Application.DTOs.Knowledge;

public class CreateKnowledgeArticleRequest
{
    [Required]
    [MaxLength(250)]
    public string Title { get; set; } = string.Empty;

    [Required]
    public string Body { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int CategoryId { get; set; }
}

public class KnowledgeArticleDto
{
    public long ArticleId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public DateTime? ReviewedAt { get; set; }
    public DateTime? PublishedAt { get; set; }
}
