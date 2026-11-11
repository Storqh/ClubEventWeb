using System.ComponentModel.DataAnnotations;

namespace ClubEventWeb.Models;

public sealed class ClubPost
{
    public int Id { get; set; }

    [Required, StringLength(160)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(10000)]
    public string Content { get; set; } = string.Empty;

    [Required, StringLength(450)]
    public string AuthorUserId { get; set; } = string.Empty;

    [Required, StringLength(256)]
    public string AuthorDisplayName { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public ICollection<ClubPostComment> Comments { get; set; } = new List<ClubPostComment>();
}
